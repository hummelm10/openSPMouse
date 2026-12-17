using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace OpenSPMouse.OnshapeBrowserHost;

internal static class Program
{
    private const uint GaRoot = 2;
    private const int PipeConnectTimeoutMs = 250;

    private static async Task<int> Main(string[] args)
    {
        var allowed = ReadAllowedOrigins();
        var caller = args.FirstOrDefault(arg => arg.StartsWith("chrome-extension://",
            StringComparison.Ordinal));
        if (allowed is null || !HostProtocol.IsAllowedCaller(caller, allowed))
        {
            Console.Error.WriteLine("OpenSPMouse browser host: caller is not allowlisted.");
            return 2;
        }

        var tracker = new BrowserReportTracker();
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        try
        {
            while (await ReadNativeMessageAsync(input) is { } message)
            {
                if (!HostProtocol.TryParseSnapshot(message, out var snapshot))
                {
                    await WriteAcknowledgmentAsync(output, false);
                    continue;
                }
                // MV3 service workers receive --parent-window=0. Sample the
                // actual foreground browser HWND for each extension report.
                // A prior active window receives an inactive report first.
                var window = GetForegroundBrowserWindow();
                var reports = tracker.Apply(snapshot, window.ForegroundWindow,
                    window.Browser);
                var sent = false;
                foreach (var report in reports)
                    sent = await ForwardAsync(report) || sent;
                await WriteAcknowledgmentAsync(output, sent);
            }
            return 0;
        }
        catch (Exception ex) when (ex is IOException or EndOfStreamException or
                                   OperationCanceledException)
        {
            Console.Error.WriteLine("OpenSPMouse browser host: native message stream ended.");
            return 3;
        }
    }

    private static IReadOnlyList<string>? ReadAllowedOrigins()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "host-config.json");
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > HostProtocol.MaxMessageBytes)
                return null;
            using var document = JsonDocument.Parse(File.ReadAllBytes(path),
                new JsonDocumentOptions { MaxDepth = 3 });
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("allowedExtensionOrigins", out var values) ||
                values.ValueKind != JsonValueKind.Array || values.GetArrayLength() is 0 or > 8)
                return null;
            var origins = values.EnumerateArray()
                .Select(value => value.ValueKind == JsonValueKind.String
                    ? value.GetString() : null).ToArray();
            if (origins.Any(value => !HostProtocol.TryNormalizeExtensionOrigin(
                    value, out _))) return null;
            return origins.Select(value => value!).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                                   JsonException) { return null; }
    }

    private static (long ForegroundWindow, string Browser) GetForegroundBrowserWindow()
    {
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero || !IsWindow(foreground))
            return (0, string.Empty);
        var root = GetAncestor(foreground, GaRoot);
        if (root == IntPtr.Zero) root = foreground;
        _ = GetWindowThreadProcessId(root, out var processId);
        if (processId == 0) return (0, string.Empty);
        try
        {
            using var process = Process.GetProcessById(checked((int)processId));
            var browser = process.ProcessName.ToLowerInvariant() + ".exe";
            return browser is "chrome.exe" or "msedge.exe"
                ? (root.ToInt64(), browser) : (0, string.Empty);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or
                                   OverflowException or Win32Exception)
        { return (0, string.Empty); }
    }

    private static async Task<byte[]?> ReadNativeMessageAsync(Stream input)
    {
        var header = new byte[4];
        if (!await ReadExactOrEofAsync(input, header)) return null;
        var length = BinaryPrimitives.ReadUInt32LittleEndian(header);
        if (length is 0 or > HostProtocol.MaxMessageBytes)
            throw new IOException("Native message exceeded the limit.");
        var message = new byte[length];
        if (!await ReadExactOrEofAsync(input, message))
            throw new EndOfStreamException();
        return message;
    }

    private static async Task<bool> ReadExactOrEofAsync(Stream input, byte[] buffer)
    {
        var count = 0;
        while (count < buffer.Length)
        {
            var read = await input.ReadAsync(buffer.AsMemory(count));
            if (read == 0)
            {
                if (count == 0) return false;
                throw new EndOfStreamException();
            }
            count += read;
        }
        return true;
    }

    private static async Task WriteAcknowledgmentAsync(Stream output, bool desktopConnected)
    {
        var response = JsonSerializer.SerializeToUtf8Bytes(new
        {
            version = 2,
            desktopConnected
        });
        var header = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(header, (uint)response.Length);
        await output.WriteAsync(header);
        await output.WriteAsync(response);
        await output.FlushAsync();
    }

    private static async Task<bool> ForwardAsync(BrowserTargetReport report)
    {
        try
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(report);
            if (payload.Length >= HostProtocol.MaxMessageBytes) return false;
            using var pipe = new NamedPipeClientStream(".", HostProtocol.PipeName,
                PipeDirection.Out, PipeOptions.Asynchronous);
            using var timeout = new CancellationTokenSource(PipeConnectTimeoutMs);
            await pipe.ConnectAsync(PipeConnectTimeoutMs, timeout.Token);
            await pipe.WriteAsync(payload.AsMemory(), timeout.Token);
            await pipe.WriteAsync(new byte[] { (byte)'\n' }, timeout.Token);
            await pipe.FlushAsync(timeout.Token);
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or
                                   UnauthorizedAccessException or
                                   OperationCanceledException) { return false; }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

}
