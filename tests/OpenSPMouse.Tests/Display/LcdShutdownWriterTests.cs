using OpenSPMouse.App;

namespace OpenSPMouse.Tests.Display;

public sealed class LcdShutdownWriterTests
{
    [Fact]
    public async Task FinalFrameWaitsForPriorRefreshThenReleasesGate()
    {
        using var gate = new SemaphoreSlim(0, 1);
        var writeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writeTask = LcdShutdownWriter.WriteAsync(gate, _ =>
        {
            writeStarted.SetResult();
            return Task.CompletedTask;
        }, TimeSpan.FromSeconds(2));

        Assert.False(writeStarted.Task.IsCompleted);
        gate.Release();
        Assert.Equal(LcdShutdownWriteResult.Completed, await writeTask.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.True(writeStarted.Task.IsCompleted);
        Assert.True(gate.Wait(0));
    }

    [Fact]
    public async Task BusyRefreshCannotBlockExitIndefinitely()
    {
        using var gate = new SemaphoreSlim(0, 1);
        var invoked = false;
        var result = await LcdShutdownWriter.WriteAsync(gate, _ =>
        {
            invoked = true;
            return Task.CompletedTask;
        }, TimeSpan.FromMilliseconds(100)).WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(LcdShutdownWriteResult.TimedOut, result);
        Assert.False(invoked);
    }

    [Fact]
    public async Task HungTransferReturnsAndDoesNotKeepRefreshGate()
    {
        using var gate = new SemaphoreSlim(1, 1);
        var unfinishedTransfer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var result = await LcdShutdownWriter.WriteAsync(gate,
            _ => unfinishedTransfer.Task, TimeSpan.FromMilliseconds(100))
            .WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(LcdShutdownWriteResult.TimedOut, result);
        Assert.True(gate.Wait(0));
        unfinishedTransfer.SetResult();
    }

    [Fact]
    public async Task DisconnectedDisplayFailureStillReleasesGate()
    {
        using var gate = new SemaphoreSlim(1, 1);
        var result = await LcdShutdownWriter.WriteAsync(gate,
            _ => Task.FromException(new IOException("LCD disconnected")),
            TimeSpan.FromSeconds(1));

        Assert.Equal(LcdShutdownWriteResult.Failed, result);
        Assert.True(gate.Wait(0));
    }
}
