using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Moq;
using MyPortfolio.Core.Entities;
using MyPortfolio.Infrastructure.Data;
using MyPortfolio.Web.Hubs;

namespace MyPortfolio.Tests;

public class MusicHubTests
{
    private readonly ListeningRooms rooms = new();
    private readonly Mock<IGroupManager> groups = new();
    private readonly Mock<IClientProxy> broadcast = new();
    private readonly Mock<IClientProxy> others = new();
    private readonly ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private MusicHub Hub(string id)
    {
        var clients = new Mock<IHubCallerClients>();
        clients.Setup(c => c.Group(It.IsAny<string>())).Returns(broadcast.Object);
        clients.Setup(c => c.OthersInGroup(It.IsAny<string>())).Returns(others.Object);
        var context = new Mock<HubCallerContext>();
        context.Setup(c => c.ConnectionId).Returns(id);
        return new MusicHub(rooms, db) { Context = context.Object, Groups = groups.Object, Clients = clients.Object };
    }

    [Fact]
    public async Task JoinRoom_AddsConnectionToGroup_AndCleansUp()
    {
        var host = Hub("host");
        var guest = Hub("guest");
        var room = await host.CreateRoom("Đêm");
        var state = await guest.JoinRoom(room.Id);
        groups.Verify(g => g.AddToGroupAsync("guest", room.Id, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(2, state.People.Length);
        await host.OnDisconnectedAsync(null);
        Assert.Equal(1, guest.ListRooms().Single().Count);
        await guest.LeaveRoom(room.Id);
        Assert.Empty(host.ListRooms());
        await Assert.ThrowsAsync<HubException>(() => guest.JoinRoom(room.Id));
    }

    [Fact]
    public async Task SendRoomMusicAction_UpdatesRoomState_AndBroadcastsToOthersInGroup()
    {
        db.PortfolioItems.Add(new PortfolioItem { Id = 7, AudioUrl = "/song.mp3", VideoUrl = "/video" });
        await db.SaveChangesAsync();
        var host = Hub("host");
        var room = await host.CreateRoom("Nhạc");
        await host.SendRoomMusicAction(room.Id, "play", "/song.mp3", 45.5, "https://invalid.test");
        others.Verify(c => c.SendCoreAsync("ReceiveMusicAction",
            It.Is<object?[]>(a => (string)a[0]! == "play" && (string)a[1]! == "/song.mp3" &&
                (double)a[2]! == 45.5 && (string)a[3]! == "/video"), It.IsAny<CancellationToken>()), Times.Once);
        var state = await Hub("late").JoinRoom(room.Id);
        Assert.Equal(7, state.Music!.Track);
        Assert.Equal(45.5, state.Music.Position);
    }

    [Fact]
    public async Task CrossRoomAndInvalidCommandsAreRejected()
    {
        var a = Hub("a");
        var b = Hub("b");
        var first = await a.CreateRoom("A");
        var second = await b.CreateRoom("B");
        await Assert.ThrowsAsync<HubException>(() => b.JoinRoom(first.Id));
        await Assert.ThrowsAsync<HubException>(() => b.Chat(first.Id, "hello"));
        await Assert.ThrowsAsync<HubException>(() => b.PlayQueue(first.Id, 7, [7], true, 0));
        await Assert.ThrowsAsync<HubException>(() => a.PlayQueue(first.Id, 7, [7], true, 0));
        await Assert.ThrowsAsync<HubException>(() => a.PlayQueue(first.Id, 7, [7], true, double.NaN));
        await Assert.ThrowsAsync<HubException>(() => b.Chat(second.Id, new string('a',281)));
        await a.Chat(first.Id, "<b>hi</b>");
        Assert.Empty((await Hub("c").JoinRoom(second.Id)).Messages);
        await a.LeaveRoom(first.Id);
        await Assert.ThrowsAsync<HubException>(() => a.Chat(first.Id, "hello"));
    }
}