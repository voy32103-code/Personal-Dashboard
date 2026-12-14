using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using MyPortfolio.Infrastructure.Data;
using Npgsql;

namespace MyPortfolio.Web.Infrastructure;

public static class AudioFiles
{
    public const string DuplicateMessage = "Tệp âm thanh này đã có trong kho nhạc.";
    public const int MaxMb = 100;
    public const long MaxBytes = MaxMb * 1024L * 1024;
    // One recording, an optional cover (10 MiB), multipart headers and text.
    public const long RequestBytes = MaxBytes + 12 * 1024 * 1024;
    public const string Accept = ".mp3,.wav,.ogg,.flac,.m4a,.aac";

    public static string? Validate(IFormFile file)
    {
        if (file.Length == 0) return "Tệp âm thanh trống.";
        if (file.Length > MaxBytes) return $"File audio không được vượt quá {MaxMb}MB.";
        if (!Accept.Split(',').Contains(Path.GetExtension(file.FileName), StringComparer.OrdinalIgnoreCase))
            return $"Chỉ chấp nhận tệp âm thanh ({Accept}).";
        return null;
    }

    public static bool HasAudioHeader(string extension, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12) return false;
        var id3 = bytes.StartsWith("ID3"u8);
        var frameSync = bytes[0] == 0xff && (bytes[1] & 0xe0) == 0xe0;
        return extension.ToLowerInvariant() switch
        {
            ".flac" => bytes.StartsWith("fLaC"u8) || id3,
            ".m4a" => bytes[4..].StartsWith("ftyp"u8),
            ".wav" => (bytes.StartsWith("RIFF"u8) || bytes.StartsWith("RF64"u8)) &&
                      bytes[8..].StartsWith("WAVE"u8),
            ".ogg" => bytes.StartsWith("OggS"u8),
            ".mp3" => id3 || frameSync,
            ".aac" => id3 || frameSync || bytes.StartsWith("ADIF"u8),
            _ => false
        };
    }

    // The server hashes the original bytes, never a browser-supplied digest.
    public static async Task<(string? Digest, string? Error)> InspectAsync(
        IFormFile file, ApplicationDbContext db, int? excludeId, CancellationToken ct)
    {
        if (Validate(file) is { } problem) return (null, problem);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var input = file.OpenReadStream();
        var block = new byte[64 * 1024];
        var count = await input.ReadAtLeastAsync(block, 12, false, ct);
        if (!HasAudioHeader(Path.GetExtension(file.FileName), block.AsSpan(0, count)))
            return (null, "Nội dung âm thanh không khớp với định dạng tệp.");
        while (count > 0)
        {
            hash.AppendData(block, 0, count);
            count = await input.ReadAsync(block, ct);
        }
        var digest = Convert.ToHexString(hash.GetHashAndReset());
        if (await db.PortfolioItems.AnyAsync(x => x.AudioSha256 == digest && x.Id != excludeId, ct))
            return (digest, DuplicateMessage);
        return (digest, null);
    }

    public static bool IsDuplicate(Exception error) => error is DbUpdateException
    {
        InnerException: PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_PortfolioItems_AudioSha256"
        }
    };
}
