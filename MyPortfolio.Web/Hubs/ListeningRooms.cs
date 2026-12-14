using Microsoft.AspNetCore.SignalR;

namespace MyPortfolio.Web.Hubs;

public record Place(string Id, string Name, int Count);
public record ChatLine(string Name, int Avatar, string Text);
public record Playback(int Track, int[] Queue, bool Playing, double Position, DateTimeOffset Updated,
    string Sender, long Revision);
public record ListeningState(string Id, string Name, long Version, string[] People,
    ChatLine[] Messages, Playback? Music, string Leader)
{
    public DateTimeOffset ServerTime { get; } = DateTimeOffset.UtcNow;
}

// Single-process, transient state. Never hold the lock during a query or broadcast.
public sealed class ListeningRooms
{
    private sealed class Room(string title)
    {
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public string Name { get; } = title;
        public long Version;
        public int NextNumber;
        public Dictionary<string, int> Members { get; } = [];
        public Queue<ChatLine> Messages { get; } = new();
        public Playback? Music;
        public ListeningState Snapshot() => new(Id, Name, Version,
            Members.Values.Select(n => $"Khách {n}").ToArray(), Messages.ToArray(),
            Music, Members.Keys.First());
    }

    private readonly object gate = new();
    private readonly Dictionary<string, Room> rooms = [];
    private readonly Dictionary<string, Room> memberships = [];

    public Place[] List()
    {
        lock (gate)
            return rooms.Values.Select(r => new Place(r.Id, r.Name, r.Members.Count)).ToArray();
    }

    private static string Clean(string? text, int limit)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > limit || text.Any(char.IsControl))
            throw new HubException($"Nội dung cần từ 1 đến {limit} ký tự.");
        return text.Trim();
    }

    private Room Member(string connection, string? id)
    {
        if (!memberships.TryGetValue(connection, out var room) || (id != null && room.Id != id))
            throw new HubException("Bạn chưa tham gia phòng này.");
        return room;
    }

    public string Current(string connection)
    {
        lock (gate) return Member(connection, null).Id;
    }

    public ListeningState Enter(string connection, string? id, string? title = null)
    {
        lock (gate)
        {
            if (memberships.TryGetValue(connection, out var old))
            {
                if (id == old.Id) return old.Snapshot();
                throw new HubException("Hãy rời phòng hiện tại trước.");
            }
            Room room;
            if (id == null && title != null)
            {
                room = new Room(Clean(title, 36));
                rooms.Add(room.Id, room);
            }
            else if (id == null || !rooms.TryGetValue(id, out room!))
                throw new HubException("Phòng này đã đóng.");
            memberships.Add(connection, room);
            room.Members.Add(connection, ++room.NextNumber);
            room.Version++;
            return room.Snapshot();
        }
    }

    public ListeningState? Exit(string connection, string? id = null)
    {
        lock (gate)
        {
            if (!memberships.TryGetValue(connection, out var room) || (id != null && id != room.Id))
                return null;
            memberships.Remove(connection);
            room.Members.Remove(connection);
            room.Version++;
            if (room.Members.Count > 0) return room.Snapshot();
            rooms.Remove(room.Id);
            return null;
        }
    }

    public ListeningState Chat(string connection, string id, string text)
    {
        lock (gate)
        {
            var room = Member(connection, id ?? throw new HubException("Sai phòng."));
            var number = room.Members[connection];
            room.Messages.Enqueue(new($"Khách {number}", (number - 1) % 4, Clean(text, 280)));
            if (room.Messages.Count > 50) room.Messages.Dequeue();
            room.Version++;
            return room.Snapshot();
        }
    }

    public ListeningState Change(string connection, string id, int track, int[] queue, bool playing, double time)
    {
        lock (gate)
        {
            var room = Member(connection, id);
            room.Music = new(track, queue, playing, time, DateTimeOffset.UtcNow, connection, ++room.Version);
            return room.Snapshot();
        }
    }
}