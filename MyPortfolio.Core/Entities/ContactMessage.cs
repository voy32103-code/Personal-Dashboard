using System.ComponentModel.DataAnnotations;

namespace MyPortfolio.Core.Entities;

public class ContactMessage
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = string.Empty;
    [MaxLength(254)] public string Email { get; set; } = string.Empty;
    [MaxLength(5000)] public string Message { get; set; } = string.Empty;
    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;
}
