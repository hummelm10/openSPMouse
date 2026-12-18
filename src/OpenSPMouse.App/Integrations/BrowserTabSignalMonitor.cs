using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace OpenSPMouse.App.Integrations;

/// <summary>
/// Receives the experimental browser extension's active-site signal. A site
/// profile is never selected from a browser process name or window title alone.
/// No page URL, document identifier, or page content is received.
/// </summary>
internal sealed class BrowserTabSignalMonitor : IDisposable
{
    internal const string PipeName = "OpenSPMouse.BrowserTarget.v2";
    private const int MaxMessageBytes = 4096;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly CancellationTokenSource _stop = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly BrowserTabSignalState _state = new();
    private NamedPipeServerStream? _listener;
    private Task? _loop;

    internal void Start() => _loop ??= Task.Run(ReceiveLoopAsync);

    internal string? VerifiedOrigin(nint foregroundWindow, string? foregroundExecutable,
        TimeSpan? maximumAge = null) =>
        _state.VerifiedOrigin((long)RootWindow(foregroundWindow),
            foregroundExecutable, _clock.Elapsed, maximumAge);

    internal string? VerifiedPage(nint foregroundWindow, string? foregroundExecutable,
        TimeSpan? maximumAge = null) =>
        _state.VerifiedPage((long)RootWindow(foregroundWindow),
            foregroundExecutable, _clock.Elapsed, maximumAge);

    internal (string Origin, string? Page)? VerifiedTarget(nint foregroundWindow,
        string? foregroundExecutable, TimeSpan? maximumAge = null) =>
        _state.VerifiedTarget((long)RootWindow(foregroundWindow),
            foregroundExecutable, _clock.Elapsed, maximumAge);

    internal (string Origin, string Page)? VerifiedKeyboardTarget(nint foregroundWindow,
        string? foregroundExecutable, TimeSpan? maximumAge = null) =>
        _state.VerifiedKeyboardTarget((long)RootWindow(foregroundWindow),
            foregroundExecutable, _clock.Elapsed, maximumAge);

    private async Task ReceiveLoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In,
                    1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                _listener = pipe;
                await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                deadline.CancelAfter(TimeSpan.FromSeconds(2));
                var message = await ReadBoundedLineAsync(pipe, deadline.Token)
                    .ConfigureAwait(false);
                if (message is not null && BrowserTabSignal.TryParse(message, out var signal) &&
                    IsBrowserWindow(signal.ForegroundWindow, signal.Browser))
                    _state.Apply(signal with
                        { ForegroundWindow = (long)RootWindow((nint)signal.ForegroundWindow) },
                        _clock.Elapsed);
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { break; }
            catch (OperationCanceledException) { /* A stalled sender loses this update. */ }
            catch (IOException)
            {
                // A browser can disconnect between reports. A pipe-name conflict
                // should not cause a tight retry loop.
                try { await Task.Delay(250, _stop.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }
            catch (UnauthorizedAccessException) { break; }
            catch (ObjectDisposedException) when (_stop.IsCancellationRequested) { break; }
            finally { _listener = null; }
        }
    }

    private static async Task<string?> ReadBoundedLineAsync(Stream stream,
        CancellationToken token)
    {
        var bytes = new byte[MaxMessageBytes + 1];
        var length = 0;
        while (length < bytes.Length)
        {
            var read = await stream.ReadAsync(bytes.AsMemory(length, 1), token)
                .ConfigureAwait(false);
            if (read == 0) return null;
            if (bytes[length] == (byte)'\n')
            {
                try { return StrictUtf8.GetString(bytes, 0, length).TrimEnd('\r'); }
                catch (DecoderFallbackException) { return null; }
            }
            length++;
        }
        return null;
    }

    private static bool IsBrowserWindow(long value, string browser)
    {
        if (value <= 0 || value > nint.MaxValue || !BrowserTabSignal.IsBrowser(browser))
            return false;
        var window = RootWindow((nint)value);
        if (window == 0 || !IsWindow(window)) return false;
        GetWindowThreadProcessId(window, out var processId);
        if (processId == 0) return false;
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return string.Equals(process.ProcessName + ".exe", browser,
                StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    internal static nint RootWindow(nint window)
    {
        if (window == 0) return 0;
        var root = GetAncestor(window, 2); // GA_ROOT
        return root == 0 ? window : root;
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener?.Dispose();
        // The receive loop still observes the cancellation token while its
        // pending pipe read unwinds. Dispose the source only after it exits.
        if (_loop is { } loop)
            _ = loop.ContinueWith(_ => _stop.Dispose(), TaskScheduler.Default);
        else
            _stop.Dispose();
    }

    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
}

internal readonly record struct BrowserTabSignal(
    bool Active, string? Origin, long ForegroundWindow, int BrowserWindowId,
    string Browser, string? Page = null, bool KeyboardReady = false)
{
    internal static bool IsBrowser(string? browser) =>
        string.Equals(browser, "chrome.exe", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(browser, "msedge.exe", StringComparison.OrdinalIgnoreCase);

    internal static bool IsPage(string? page) =>
        page is "part-studio" or "assembly" or "drawing";

    internal static bool TryParse(string json, out BrowserTabSignal signal)
    {
        signal = default;
        try
        {
            using var document = JsonDocument.Parse(json,
                new JsonDocumentOptions { MaxDepth = 4 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                root.EnumerateObject().Any(property => property.Name is not
                    ("version" or "active" or "origin" or "foregroundWindow" or
                     "browserWindowId" or "browser" or "page" or "keyboardReady")) ||
                !root.TryGetProperty("version", out var version) ||
                !version.TryGetInt32(out var number) || number != 2 ||
                !root.TryGetProperty("active", out var active) ||
                active.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                !root.TryGetProperty("foregroundWindow", out var handle) ||
                !handle.TryGetInt64(out var foregroundWindow) || foregroundWindow <= 0 ||
                !root.TryGetProperty("browserWindowId", out var windowIdValue) ||
                !windowIdValue.TryGetInt32(out var browserWindowId) || browserWindowId <= 0 ||
                !root.TryGetProperty("browser", out var browserValue) ||
                browserValue.ValueKind != JsonValueKind.String)
                return false;
            var browser = browserValue.GetString();
            if (!IsBrowser(browser)) return false;
            string? origin = null;
            string? page = null;
            if (active.GetBoolean())
            {
                if (!root.TryGetProperty("origin", out var originValue) ||
                    originValue.ValueKind != JsonValueKind.String)
                    return false;
                origin = originValue.GetString();
                if (!string.Equals(origin, "https://cad.onshape.com",
                    StringComparison.OrdinalIgnoreCase)) return false;
                if (root.TryGetProperty("page", out var pageValue))
                {
                    if (pageValue.ValueKind != JsonValueKind.String ||
                        !IsPage(pageValue.GetString())) return false;
                    page = pageValue.GetString();
                }
                var keyboardReady = false;
                if (root.TryGetProperty("keyboardReady", out var readyValue))
                {
                    if (readyValue.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                        return false;
                    keyboardReady = readyValue.GetBoolean();
                    if (keyboardReady && page is not ("part-studio" or "assembly"))
                        return false;
                }
                signal = new BrowserTabSignal(true, origin,
                    foregroundWindow, browserWindowId, browser!, page, keyboardReady);
                return true;
            }
            else if (root.TryGetProperty("page", out _) ||
                     root.TryGetProperty("keyboardReady", out _)) return false;
            signal = new BrowserTabSignal(false, origin,
                foregroundWindow, browserWindowId, browser!, page);
            return true;
        }
        catch (JsonException) { return false; }
        catch (FormatException) { return false; }
        catch (InvalidOperationException) { return false; }
    }
}

/// <summary>Monotonic, window-scoped active-tab cache with a short expiry.</summary>
internal sealed class BrowserTabSignalState
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ConfirmationInterval = TimeSpan.FromMilliseconds(250);
    private readonly Dictionary<long,
        (string Browser, int BrowserWindowId, string Origin, string? Page,
            TimeSpan At, bool Confirmed, bool KeyboardReady)> _active = [];
    private readonly object _gate = new();

    internal void Apply(BrowserTabSignal signal, TimeSpan now)
    {
        lock (_gate)
        {
            foreach (var stale in _active.Where(entry => now - entry.Value.At > MaxAge)
                .Select(entry => entry.Key).ToArray())
                _active.Remove(stale);
            if (!signal.Active) _active.Remove(signal.ForegroundWindow);
            else if (signal.Origin is { } origin)
            {
                if (_active.Count >= 16 && !_active.ContainsKey(signal.ForegroundWindow))
                    _active.Remove(_active.OrderBy(entry => entry.Value.At).First().Key);
                var confirmed = _active.TryGetValue(signal.ForegroundWindow, out var previous) &&
                    previous.BrowserWindowId == signal.BrowserWindowId &&
                    string.Equals(previous.Browser, signal.Browser, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(previous.Origin, origin, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(previous.Page, signal.Page, StringComparison.Ordinal) &&
                    now >= previous.At && now - previous.At <= MaxAge &&
                    (previous.Confirmed || now - previous.At >= ConfirmationInterval);
                _active[signal.ForegroundWindow] =
                    (signal.Browser, signal.BrowserWindowId, origin,
                        signal.Page, now, confirmed, signal.KeyboardReady);
            }
        }
    }

    internal string? VerifiedOrigin(long foregroundWindow, string? foregroundExecutable,
        TimeSpan now, TimeSpan? maximumAge = null)
        => Verified(foregroundWindow, foregroundExecutable, now, maximumAge)?.Origin;

    internal string? VerifiedPage(long foregroundWindow, string? foregroundExecutable,
        TimeSpan now, TimeSpan? maximumAge = null)
        => Verified(foregroundWindow, foregroundExecutable, now, maximumAge)?.Page;

    internal (string Origin, string? Page)? VerifiedTarget(long foregroundWindow,
        string? foregroundExecutable, TimeSpan now, TimeSpan? maximumAge = null)
    {
        var verified = Verified(foregroundWindow, foregroundExecutable, now, maximumAge);
        return verified is { } target ? (target.Origin, target.Page) : null;
    }

    internal (string Origin, string Page)? VerifiedKeyboardTarget(long foregroundWindow,
        string? foregroundExecutable, TimeSpan now, TimeSpan? maximumAge = null)
    {
        var verified = Verified(foregroundWindow, foregroundExecutable, now, maximumAge);
        return verified is { KeyboardReady: true, Page: "part-studio" or "assembly" } target
            ? (target.Origin, target.Page!) : null;
    }

    private (string Origin, string? Page, bool KeyboardReady)? Verified(long foregroundWindow,
        string? foregroundExecutable, TimeSpan now, TimeSpan? maximumAge)
    {
        if (foregroundWindow <= 0 || foregroundExecutable is null) return null;
        var ageLimit = maximumAge is { } requested && requested < MaxAge
            ? requested : MaxAge;
        if (ageLimit <= TimeSpan.Zero) return null;
        var fileName = Path.GetFileName(foregroundExecutable);
        lock (_gate)
            return _active.TryGetValue(foregroundWindow, out var entry) &&
                   entry.Confirmed && now >= entry.At && now - entry.At <= ageLimit &&
                   string.Equals(fileName, entry.Browser, StringComparison.OrdinalIgnoreCase)
                ? (entry.Origin, entry.Page, entry.KeyboardReady) : null;
    }
}
