using Focus.Avatar;
using Focus.Avatar.Protocol;

namespace Focus.Backend.Tests;

public sealed class AvatarSessionControllerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PauseStaysEnabledDuringPollingAndOnlySendsIfSessionStillActive(bool stillActive)
    {
        var session = Guid.NewGuid();
        var refresh = new TaskCompletionSource<string>();
        var verbs = new List<string>();
        using var controller = new SessionController(session, false, (_, verb, _) =>
        {
            verbs.Add(verb);
            return verbs.Count == 2 ? refresh.Task : Task.FromResult("");
        }, reply =>
        {
            var message = AvatarMessage.Reply(session, "ok");
            message.status = reply == "changed" ? "Paused" : "Active";
            return message;
        });

        controller.Tick(0);
        controller.Tick(1);
        Assert.True(controller.CanCommand(AvatarProtocol.Pause));
        controller.Tick(3);
        Assert.True(controller.CanCommand(AvatarProtocol.Pause));
        Assert.False(controller.Busy);
        controller.Command(AvatarProtocol.Pause);
        controller.Command(AvatarProtocol.Pause);
        Assert.True(controller.Busy);
        Assert.Equal(2, verbs.Count);

        refresh.SetResult(stillActive ? "" : "changed");
        controller.Tick(4);
        if (stillActive)
            Assert.Equal(new[] { "snapshot", "snapshot", "pause" }, verbs);
        else
        {
            Assert.Equal(new[] { "snapshot", "snapshot" }, verbs);
            Assert.True(controller.CanCommand(AvatarProtocol.Resume));
        }
    }

    [Fact]
    public void LivePollingKeepsControlsEnabledAndFallsBackForOlderAgents()
    {
        var session = Guid.NewGuid();
        var verbs = new List<string>();
        using var controller = new SessionController(session, false, (_, verb, _) =>
        {
            verbs.Add(verb);
            return Task.FromResult(verb == AvatarProtocol.LiveSnapshot ? "rejected" : "ok");
        }, reply =>
        {
            var message = AvatarMessage.Reply(session, reply);
            if (reply == "ok")
            {
                message.status = "Active";
                message.telemetryAllowed = true;
            }
            return message;
        });
        controller.Tick(0);
        controller.Tick(.1f);
        controller.Tick(.6f);
        Assert.True(controller.CanCommand(AvatarProtocol.Pause));
        controller.Tick(.7f);
        controller.Tick(.8f);
        controller.Tick(3);
        Assert.Equal(new[] { "snapshot", "live-snapshot", "snapshot", "snapshot" }, verbs);
    }

    [Fact]
    public void DesktopCanBeOpenedWhenSessionSnapshotIsUnavailable()
    {
        var session = Guid.NewGuid();
        var verbs = new List<string>();
        using var controller = new SessionController(session, true, (_, verb, _) =>
        {
            verbs.Add(verb);
            return Task.FromResult("accepted");
        }, reply => AvatarMessage.Reply(session, reply));
        Assert.True(controller.CanCommand(AvatarProtocol.OpenDesktop));
        controller.Command(AvatarProtocol.OpenDesktop);
        controller.Tick(0);
        Assert.Equal("Focus Assistant opened.", controller.Feedback);
        Assert.Equal(AvatarProtocol.OpenDesktop, verbs[0]);
    }
}
