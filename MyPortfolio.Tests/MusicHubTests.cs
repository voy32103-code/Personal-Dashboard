using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Moq;
using MyPortfolio.Web.Hubs;
using Xunit;

namespace MyPortfolio.Tests
{
    public class MusicHubTests
    {
        [Fact]
        public async Task JoinRoom_AddsConnectionToGroup_AndLogs()
        {
            // Arrange
            var loggerMock = new Mock<ILogger<MusicHub>>();
            var hub = new MusicHub(loggerMock.Object);

            var groupManagerMock = new Mock<IGroupManager>();
            groupManagerMock
                .Setup(g => g.AddToGroupAsync("conn-123", "party-room", It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            var hubCallerClientsMock = new Mock<IHubCallerClients>();
            var callerMock = new Mock<ISingleClientProxy>();
            hubCallerClientsMock.Setup(c => c.Caller).Returns(callerMock.Object);

            var hubCallerContextMock = new Mock<HubCallerContext>();
            hubCallerContextMock.Setup(c => c.ConnectionId).Returns("conn-123");

            hub.Groups = groupManagerMock.Object;
            hub.Clients = hubCallerClientsMock.Object;
            hub.Context = hubCallerContextMock.Object;

            // Act
            await hub.JoinRoom("party-room");

            // Assert
            groupManagerMock.Verify(g => g.AddToGroupAsync("conn-123", "party-room", It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task SendRoomMusicAction_UpdatesRoomState_AndBroadcastsToOthersInGroup()
        {
            // Arrange
            var loggerMock = new Mock<ILogger<MusicHub>>();
            var hub = new MusicHub(loggerMock.Object);

            var hubCallerClientsMock = new Mock<IHubCallerClients>();
            var othersInGroupMock = new Mock<IClientProxy>();
            hubCallerClientsMock.Setup(c => c.OthersInGroup("party-room")).Returns(othersInGroupMock.Object);

            var hubCallerContextMock = new Mock<HubCallerContext>();
            hubCallerContextMock.Setup(c => c.ConnectionId).Returns("conn-123");

            hub.Clients = hubCallerClientsMock.Object;
            hub.Context = hubCallerContextMock.Object;

            // Act
            await hub.SendRoomMusicAction("party-room", "play", "https://example.com/audio.mp3", 45.5, "https://youtube.com/watch?v=123");

            // Assert
            othersInGroupMock.Verify(
                c => c.SendCoreAsync("ReceiveMusicAction",
                    It.Is<object[]>(args =>
                        (string)args[0] == "play" &&
                        (string)args[1] == "https://example.com/audio.mp3" &&
                        (double)args[2] == 45.5 &&
                        (string)args[3] == "https://youtube.com/watch?v=123"),
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }
    }
}
