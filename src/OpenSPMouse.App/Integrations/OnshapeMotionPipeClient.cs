using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using OpenSPMouse.Core;

namespace OpenSPMouse.App.Integrations;

/// <summary>
/// Source-only, opt-in transport for OpenSPMouse-owned normalized motion.
/// This is not an implementation of Onshape's browser camera protocol.
/// Publishing replaces the latest frame and never performs pipe I/O on the
/// HID or UI thread. The separate research service must verify focus again.
/// </summary>
internal sealed class OnshapeMotionPipeClient : IAsyncDisposable
{
    internal const string PipeName = "OpenSPMouse.Onshape.Motion.v1";
    private static readonly TimeSpan MotionAge = TimeSpan.FromMilliseconds(200);
    private readonly string _pipeName;
    private readonly Guid _session = Guid.NewGuid();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly object _stateLock = new();
    private readonly SemaphoreSlim _changed = new(0, 1);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _writer;
    private OnshapeMotionTarget? _latest;
    private TimeSpan _latestAt;
    private long _sequence;
    private int _stopping;
    private volatile bool _connectedActive;

    internal OnshapeMotionPipeClient(string pipeName = PipeName)
    {
        if (string.IsNullOrWhiteSpace(pipeName))
            throw new ArgumentException("A pipe name is required.", nameof(pipeName));
        _pipeName = pipeName;
        _writer = Task.Run(WriteLoopAsync);
    }

    internal void Publish(OnshapeMotionTarget target)
    {
        OnshapeMotionIpcCodec.Validate(target);
        if (Volatile.Read(ref _stopping) != 0) return;
        lock (_stateLock)
        {
            _latest = target;
            _latestAt = _clock.Elapsed;
        }
        Wake();
    }

    internal void Revoke()
    {
        lock (_stateLock)
        {
            _latest = null;
            _latestAt = _clock.Elapsed;
        }
        Wake();
    }

    private OnshapeMotionTarget? Current()
    {
        lock (_stateLock)
            return _latest is { } latest && _clock.Elapsed - _latestAt < MotionAge
                ? latest : null;
    }

    private void Wake()
    {
        try { _changed.Release(); }
        catch (SemaphoreFullException) { /* One pending wake-up is sufficient. */ }
    }

    private async Task WriteLoopAsync()
    {
        NamedPipeClientStream? pipe = null;
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var target = Current();
                if (target is null)
                {
                    if (pipe is not null)
                    {
                        if (_connectedActive)
                        {
                            try
                            {
                                await WriteAsync(pipe, OnshapeMotionIpcCodec.Inactive(
                                    _session, Interlocked.Increment(ref _sequence)), _stop.Token);
                            }
                            catch (IOException) { /* Disconnect revokes on the service. */ }
                            catch (ObjectDisposedException) { }
                        }
                        _connectedActive = false;
                        await pipe.DisposeAsync();
                        pipe = null;
                    }
                    await _changed.WaitAsync(_stop.Token);
                    continue;
                }

                if (pipe is null)
                {
                    var candidate = new NamedPipeClientStream(".", _pipeName,
                        PipeDirection.Out, PipeOptions.Asynchronous);
                    try
                    {
                        await candidate.ConnectAsync(100, _stop.Token);
                        pipe = candidate;
                    }
                    catch (Exception ex) when (ex is TimeoutException or IOException or
                        UnauthorizedAccessException or
                        OperationCanceledException && !_stop.IsCancellationRequested)
                    {
                        await candidate.DisposeAsync();
                        await Task.Delay(200, _stop.Token);
                        continue;
                    }
                    catch
                    {
                        await candidate.DisposeAsync();
                        throw;
                    }
                }

                try
                {
                    // Recheck after connecting: a focus loss must not send the
                    // older active frame when the pipe appears late.
                    target = Current();
                    if (target is null) continue;
                    await WriteAsync(pipe, OnshapeMotionIpcCodec.Active(_session,
                        Interlocked.Increment(ref _sequence), target.Value), _stop.Token);
                    _connectedActive = true;
                    // At most about 60 reports/s. Focus revocation can wait at
                    // most one interval; the service also has its own 250ms TTL.
                    await Task.Delay(16, _stop.Token);
                }
                catch (IOException)
                {
                    _connectedActive = false;
                    await pipe.DisposeAsync();
                    pipe = null;
                }
                catch (ObjectDisposedException)
                {
                    _connectedActive = false;
                    pipe = null;
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        finally
        {
            // A broken or canceled pipe is an implicit revoke on the service.
            _connectedActive = false;
            if (pipe is not null) await pipe.DisposeAsync();
        }
    }

    private static async Task WriteAsync(Stream pipe, byte[] payload,
        CancellationToken token)
    {
        var line = new byte[payload.Length + 1];
        payload.CopyTo(line, 0);
        line[^1] = (byte)'\n';
        await pipe.WriteAsync(line, token);
        await pipe.FlushAsync(token);
    }

    internal async Task StopAsync(TimeSpan maximumWait)
    {
        if (Interlocked.Exchange(ref _stopping, 1) != 0) return;
        Revoke();
        var until = _clock.Elapsed + maximumWait;
        while (_connectedActive && _clock.Elapsed < until)
            await Task.Delay(5);
        _stop.Cancel();
        try { await _writer.WaitAsync(TimeSpan.FromMilliseconds(150)); }
        catch (TimeoutException)
        {
            _ = _writer.ContinueWith(_ => Cleanup(), TaskScheduler.Default);
            return;
        }
        catch (Exception)
        {
            // This optional research transport must never block normal exit.
        }
        Cleanup();
    }

    private void Cleanup()
    {
        _changed.Dispose();
        _stop.Dispose();
    }

    public ValueTask DisposeAsync() => new(StopAsync(TimeSpan.FromMilliseconds(150)));
}

internal readonly record struct OnshapeMotionTarget(string Page, string Browser,
    long ForegroundWindow, MotionFrame Motion);

internal static class OnshapeMotionIpcCodec
{
    private const int MaxPayloadBytes = 4096;
    private const string Origin = "https://cad.onshape.com";

    internal static void Validate(OnshapeMotionTarget target)
    {
        if (target.Page is not ("part-studio" or "assembly") ||
            target.Browser is not ("chrome.exe" or "msedge.exe") ||
            target.ForegroundWindow <= 0 || !Normalized(target.Motion))
            throw new ArgumentException("The Onshape motion target is invalid.", nameof(target));
    }

    internal static byte[] Active(Guid session, long sequence,
        OnshapeMotionTarget target)
    {
        Validate(target);
        return Serialize(writer =>
        {
            Header(writer, session, sequence, true);
            writer.WriteString("origin", Origin);
            writer.WriteString("page", target.Page);
            writer.WriteString("browser", target.Browser);
            writer.WriteNumber("foregroundWindow", target.ForegroundWindow);
            writer.WriteStartObject("motion");
            writer.WriteNumber("tx", target.Motion.Tx);
            writer.WriteNumber("ty", target.Motion.Ty);
            writer.WriteNumber("tz", target.Motion.Tz);
            writer.WriteNumber("rx", target.Motion.Rx);
            writer.WriteNumber("ry", target.Motion.Ry);
            writer.WriteNumber("rz", target.Motion.Rz);
            writer.WriteEndObject();
        });
    }

    internal static byte[] Inactive(Guid session, long sequence) =>
        Serialize(writer => Header(writer, session, sequence, false));

    private static void Header(Utf8JsonWriter writer, Guid session,
        long sequence, bool active)
    {
        if (session == Guid.Empty || sequence <= 0)
            throw new ArgumentException("A valid session and sequence are required.");
        writer.WriteNumber("version", 1);
        writer.WriteString("session", session.ToString("D"));
        writer.WriteNumber("sequence", sequence);
        writer.WriteBoolean("active", active);
    }

    private static byte[] Serialize(Action<Utf8JsonWriter> content)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            content(writer);
            writer.WriteEndObject();
        }
        var bytes = stream.ToArray();
        if (bytes.Length > MaxPayloadBytes)
            throw new InvalidOperationException("Onshape motion IPC exceeded its size limit.");
        return bytes;
    }

    private static bool Normalized(MotionFrame frame) =>
        Axis(frame.Tx) && Axis(frame.Ty) && Axis(frame.Tz) &&
        Axis(frame.Rx) && Axis(frame.Ry) && Axis(frame.Rz);

    private static bool Axis(double value) => double.IsFinite(value) &&
        value is >= -1 and <= 1;
}
