namespace OpenSPMouse.App;

internal enum LcdShutdownWriteResult
{
    Completed,
    Failed,
    TimedOut
}

/// <summary>
/// Sends the final LCD frame after normal refreshes have been invalidated.
/// The deadline covers both waiting for an in-flight refresh and the final
/// write, so a stalled USB transfer cannot leave Exit waiting indefinitely.
/// </summary>
internal static class LcdShutdownWriter
{
    internal static async Task<LcdShutdownWriteResult> WriteAsync(
        SemaphoreSlim refreshGate, Func<CancellationToken, Task> write,
        TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(refreshGate);
        ArgumentNullException.ThrowIfNull(write);
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));

        using var deadline = new CancellationTokenSource(timeout);
        var gateHeld = false;
        try
        {
            await refreshGate.WaitAsync(deadline.Token);
            gateHeld = true;
            await write(deadline.Token).WaitAsync(deadline.Token);
            return LcdShutdownWriteResult.Completed;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            return LcdShutdownWriteResult.TimedOut;
        }
        catch (Exception)
        {
            return LcdShutdownWriteResult.Failed;
        }
        finally
        {
            if (gateHeld) refreshGate.Release();
        }
    }
}
