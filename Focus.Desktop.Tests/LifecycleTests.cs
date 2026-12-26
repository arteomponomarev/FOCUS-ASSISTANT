using Focus.Agent.Sync;
using Focus.Desktop.Services;
using Focus.Domain.Enums;

namespace Focus.Desktop.Tests;

public sealed class LifecycleTests
{
    [Theory]
    [InlineData(SessionStatus.Planned, true)]
    [InlineData(SessionStatus.Active, true)]
    [InlineData(SessionStatus.Paused, true)]
    [InlineData(SessionStatus.Completed, false)]
    [InlineData(SessionStatus.Cancelled, false)]
    [InlineData(null, false)]
    public void OnlyAnOwnedSelectionInAUsableStateKeepsComponents(SessionStatus? status, bool attached)
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(new ComponentPlan(attached, attached, attached),
            ComponentPlan.For(status, new Permission(true, now, true, now), true, true, true));
    }

    [Fact]
    public void CameraAndActivityRequireIndependentServerAndLocalGrants()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(new ComponentPlan(false, true, true),
            ComponentPlan.For(SessionStatus.Active, new Permission(false, null, true, now), true, true, true));
        Assert.Equal(new ComponentPlan(true, false, false),
            ComponentPlan.For(SessionStatus.Active, new Permission(true, now, true, now), true, false, false));
        Assert.Equal(new ComponentPlan(false, false, true),
            ComponentPlan.For(SessionStatus.Active, new Permission(true, null, true, null), true, true, true));
    }

    [Fact]
    public async Task GazeRequiresAnExplicitOptInDuringAnActiveCameraSession()
    {
        var workspace = new DesktopWorkspace("unused");
        Assert.False(workspace.CanTestGaze);
        Assert.False(workspace.GazeEnabled);
        await Assert.ThrowsAsync<InvalidOperationException>(() => workspace.ToggleGazeAsync());
        Assert.False(workspace.GazeEnabled);
    }

    [Fact]
    public async Task WorkerDoesNotDuplicateAndRevocationDisablesFinalUpload()
    {
        var worker = new ManagedWorker();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;
        var finalUpload = true;
        async Task Run(Action<string> _, Func<bool> mayFlush, CancellationToken ct)
        {
            Interlocked.Increment(ref started);
            entered.TrySetResult();
            try { await Task.Delay(Timeout.Infinite, ct); }
            finally { finalUpload = mayFlush(); }
        }

        worker.Start(Run, error => error.GetType().Name);
        worker.Start(Run, error => error.GetType().Name);
        try { await entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
        finally { await worker.StopAsync(discard: true); }
        Assert.Equal(1, started);
        Assert.False(finalUpload);
        Assert.Equal("Выключен", worker.Status);
    }

    [Fact]
    public async Task UnexpectedExitAndStartupErrorRemainVisibleUntilRetry()
    {
        var worker = new ManagedWorker();
        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        worker.Start((_, _, _) => throw new FileNotFoundException(), _ =>
        {
            failed.TrySetResult();
            return "Missing Player";
        });
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(SpinWait.SpinUntil(() => worker.Status == "Missing Player", TimeSpan.FromSeconds(5)));
        await worker.StopAsync();

        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        worker.Start((report, _, _) =>
        {
            report("Player closed");
            exited.TrySetResult();
            return Task.CompletedTask;
        }, _ => "Error");
        await exited.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("Player closed", worker.Status);
        await worker.StopAsync();
    }

    [Fact]
    public async Task MissingAvatarFilesFailBeforeAChildStarts()
    {
        var directory = Directory.CreateTempSubdirectory("focus-player-tests-");
        try
        {
            await Assert.ThrowsAsync<FileNotFoundException>(() =>
                AvatarPlayer.RunAsync(new DesktopSettings(AvatarFolder: directory.FullName), Guid.NewGuid(),
                    _ => throw new InvalidOperationException(), Task.CompletedTask, default));
        }
        finally { directory.Delete(); }
    }
}
