using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using MyPortfolio.Infrastructure.Data;

namespace MyPortfolio.Web.Hubs;

public class MusicHub(ListeningRooms rooms, ApplicationDbContext db) : Hub
{
    private string CallerId => Context.ConnectionId;

    public Place[] ListRooms() => rooms.List();

    public Task<ListeningState> CreateRoom(string name) => Enter(rooms.Enter(CallerId, null, name));
    public Task<ListeningState> JoinRoom(string roomName) => Enter(rooms.Enter(CallerId, roomName));

    private async Task<ListeningState> Enter(ListeningState state)
    {
        try
        {
            await Groups.AddToGroupAsync(CallerId, state.Id);
            await Clients.Group(state.Id).SendAsync("RoomState", state);
            return state;
        }
        catch
        {
            rooms.Exit(CallerId, state.Id);
            throw;
        }
    }

    public async Task LeaveRoom(string roomName)
    {
        if (rooms.Current(CallerId) != roomName) throw new HubException("Sai phòng.");
        await Groups.RemoveFromGroupAsync(CallerId, roomName);
        var remaining = rooms.Exit(CallerId, roomName);
        if (remaining != null) await Clients.Group(remaining.Id).SendAsync("RoomState", remaining);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var remaining = rooms.Exit(CallerId);
        if (remaining != null) await Clients.Group(remaining.Id).SendAsync("RoomState", remaining);
        await base.OnDisconnectedAsync(exception);
    }

    public Task Chat(string roomName, string text)
    {
        var state = rooms.Chat(CallerId, roomName, text);
        return Clients.Group(state.Id).SendAsync("RoomState", state);
    }

    public async Task PlayQueue(string roomName, int track, int[] queue, bool playing, double position)
    {
        if (rooms.Current(CallerId) != roomName || queue is not { Length: > 0 and <= 500 }
            || !queue.Contains(track) || !double.IsFinite(position) || position is < 0 or > 86400)
            throw new HubException("Lệnh phát không hợp lệ.");

        var songs = await db.PortfolioItems.AsNoTracking()
            .Where(x => queue.Contains(x.Id) && !string.IsNullOrWhiteSpace(x.AudioUrl))
            .Select(x => new { x.Id, x.AudioUrl, x.VideoUrl })
            .ToListAsync(Context.ConnectionAborted);
        if (songs.Count != queue.Length) throw new HubException("Hàng đợi có bài không hợp lệ.");

        var state = rooms.Change(CallerId, roomName, track, queue, playing, position);
        await Clients.Group(roomName).SendAsync("RoomState", state);
        var song = songs.Single(s => s.Id == track);
        await Clients.OthersInGroup(roomName).SendAsync("ReceiveMusicAction",
            playing ? "play" : "pause", song.AudioUrl, position, song.VideoUrl);
    }

    // Older clients must also join explicitly. Never relay client-supplied media URLs.
    public Task SendMusicAction(string action, string audioUrl, double currentTime, string? videoUrl = null)
        => SendRoomMusicAction(rooms.Current(CallerId), action, audioUrl, currentTime, videoUrl);

    public async Task SendRoomMusicAction(string roomName, string action, string audioUrl,
        double currentTime, string? videoUrl = null)
    {
        if (rooms.Current(CallerId) != roomName || action is not ("play" or "pause"))
            throw new HubException("Lệnh không hợp lệ.");
        if (Uri.TryCreate(audioUrl, UriKind.Absolute, out var uri)
            && uri.Authority == Context.GetHttpContext()?.Request.Host.Value)
            audioUrl = uri.PathAndQuery;
        var id = await db.PortfolioItems.Where(s => s.AudioUrl == audioUrl)
            .Select(s => s.Id).FirstOrDefaultAsync(Context.ConnectionAborted);
        await PlayQueue(roomName, id, [id], action == "play", currentTime);
    }
}