using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenSPMouse.App.Integrations;

/// <summary>
/// The authenticated SolidCraft desktop control channel. The device-app socket
/// carries cap motion; this separate channel starts tools and reports the tab.
/// Each request uses a fresh connection so a restarted SolidCraft cannot inherit
/// an authenticated session or a pending command from its previous process.
/// </summary>
internal sealed class SolidCraftControlClient : IAsyncDisposable
{
    private static readonly Regex CommandId = new("^[a-z][a-z0-9_.-]{0,127}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private readonly string _controlDirectory;
    private readonly TimeSpan _requestTimeout;
    private readonly TimeSpan _pollInterval;
    private readonly CancellationTokenSource _stop = new();
    private Task? _pollTask;
    private volatile bool _active;
    private volatile bool _available;
    private string _context = string.Empty;

    public event Action? ConnectionChanged;
    public event Action<string>? ContextChanged;
    public bool IsAvailable => _available;
    public string Context => Volatile.Read(ref _context);

    public SolidCraftControlClient() : this(
        Environment.GetEnvironmentVariable("SOLIDCRAFT_CONTROL_DIR") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SolidCraft", "control"),
        TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(400)) { }

    internal SolidCraftControlClient(string controlDirectory, TimeSpan requestTimeout,
        TimeSpan pollInterval)
    {
        _controlDirectory = controlDirectory;
        _requestTimeout = requestTimeout;
        _pollInterval = pollInterval;
        if (requestTimeout <= TimeSpan.Zero || pollInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(requestTimeout));
    }

    public void SetActive(bool active)
    {
        _active = active;
        if (active) _pollTask ??= Task.Run(() => PollLoopAsync(_stop.Token));
        else SetContext(string.Empty);
    }

    internal static string ContextForTab(string? tab) => tab?.Trim().ToUpperInvariant() switch
    {
        "MODEL" => "solidcraft.tab.solid",
        "SURFACE" => "solidcraft.tab.surface",
        "SKETCH" => "solidcraft.sketch",
        "ASSEMBLE" => "solidcraft.tab.assemble",
        "INSERT" => "solidcraft.tab.insert",
        "INSPECT" => "solidcraft.tab.inspect",
        "ANNOTATE" => "solidcraft.tab.annotate",
        "MANAGE" => "solidcraft.tab.manage",
        "VIEW" => "solidcraft.tab.view",
        "SHEET METAL" => "solidcraft.tab.sheetmetal",
        "WELDMENTS" => "solidcraft.tab.weldments",
        _ => string.Empty
    };

    internal static string ContextFromInspection(JsonElement result)
    {
        if (result.ValueKind != JsonValueKind.Object ||
            !result.TryGetProperty("ui", out var ui) || ui.ValueKind != JsonValueKind.Object ||
            !ui.TryGetProperty("tab", out var tab) || tab.ValueKind != JsonValueKind.String)
            return string.Empty;
        return ContextForTab(tab.GetString());
    }

    public async Task<AppCommandOutcome> StartToolAsync(string command,
        CancellationToken cancellationToken)
    {
        var id = command.Trim();
        if (!CommandId.IsMatch(id)) return AppCommandOutcome.Unavailable;
        var before = await RequestAsync("ui.inspect", new { }, cancellationToken)
            .ConfigureAwait(false);
        var reply = await RequestAsync("ui.start", new { command = id },
            cancellationToken).ConfigureAwait(false);
        if (reply.Outcome != AppCommandOutcome.Accepted) return reply.Outcome;
        if (reply.Result is not { } result || result.ValueKind != JsonValueKind.Object)
            return AppCommandOutcome.Unconfirmed;
        // A successful transport reply can still report a tool that was not
        // available in the current workspace. Require a matching active tool or
        // dialog, a panel/status confirmation, or an explicit pending start.
        // Check errors first: an old dialog may remain visible after a rejected
        // command, and must not make that rejected command look successful.
        if (result.TryGetProperty("status", out var status) &&
            status.ValueKind == JsonValueKind.Object &&
            status.TryGetProperty("error", out var statusError) &&
            statusError.ValueKind == JsonValueKind.True)
            return AppCommandOutcome.Failed;
        if (result.TryGetProperty("tool", out var tool) &&
            tool.ValueKind == JsonValueKind.String &&
            string.Equals(tool.GetString(), id, StringComparison.OrdinalIgnoreCase))
            return AppCommandOutcome.Accepted;
        if (result.TryGetProperty("dialog", out var dialog) &&
            dialog.ValueKind == JsonValueKind.Object)
        {
            // A toolbar action such as Press Pull can open a shared Extrude
            // dialog: the returned command ID then names the dialog engine,
            // while its title names the toolbar action that just started.
            if (dialog.TryGetProperty("error", out var error) &&
                error.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))
                return AppCommandOutcome.Failed;
            if (dialog.TryGetProperty("command", out var dialogCommand) &&
                dialogCommand.ValueKind == JsonValueKind.String)
            {
                var opened = dialogCommand.GetString();
                if (string.Equals(opened, id, StringComparison.OrdinalIgnoreCase) ||
                    (id == "solid.press_pull" && opened == "solid.extrude"))
                    return AppCommandOutcome.Accepted;
            }
        }
        if (result.TryGetProperty("pending", out var pending) &&
            pending.ValueKind == JsonValueKind.True)
            return AppCommandOutcome.Unconfirmed;
        if (NewWindows(result, before.Result))
            return AppCommandOutcome.Accepted;
        if (NewSuccessStatus(result, before.Result))
            return AppCommandOutcome.Accepted;
        var after = await RequestAsync("ui.inspect", new { }, cancellationToken)
            .ConfigureAwait(false);
        if (after.Result is { } afterState && afterState.ValueKind == JsonValueKind.Object &&
            NewFilePicker(afterState, before.Result))
            return AppCommandOutcome.Accepted;
        if (after.Result is { } afterUi && afterUi.ValueKind == JsonValueKind.Object &&
            ChangedViewSetting(id, afterUi, before.Result))
            return AppCommandOutcome.Accepted;
        // Some successful instantaneous commands (such as Compute All) leave
        // no observable tool or panel. A retry could execute them twice.
        return AppCommandOutcome.Unconfirmed;
    }

    private static bool NewWindows(JsonElement current, JsonElement? prior)
    {
        if (!current.TryGetProperty("windows", out var windows) ||
            windows.ValueKind != JsonValueKind.Array || windows.GetArrayLength() == 0)
            return false;
        return prior is not { ValueKind: JsonValueKind.Object } before ||
            !before.TryGetProperty("windows", out var previous) ||
            previous.ValueKind != JsonValueKind.Array ||
            windows.GetRawText() != previous.GetRawText();
    }

    private static bool NewSuccessStatus(JsonElement current, JsonElement? prior)
    {
        if (!current.TryGetProperty("status", out var status) ||
            status.ValueKind != JsonValueKind.Object ||
            !status.TryGetProperty("error", out var error) ||
            error.ValueKind != JsonValueKind.False ||
            !status.TryGetProperty("text", out var text) ||
            text.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(text.GetString())) return false;
        return prior is not { ValueKind: JsonValueKind.Object } before ||
            !before.TryGetProperty("status", out var previous) ||
            previous.ValueKind != JsonValueKind.Object ||
            !previous.TryGetProperty("text", out var priorText) ||
            priorText.ValueKind != JsonValueKind.String ||
            priorText.GetString() != text.GetString();
    }

    private static bool NewFilePicker(JsonElement current, JsonElement? prior) =>
        current.TryGetProperty("file_picker_busy", out var picker) &&
        picker.ValueKind == JsonValueKind.True &&
        (prior is not { ValueKind: JsonValueKind.Object } before ||
         !before.TryGetProperty("file_picker_busy", out var oldPicker) ||
         oldPicker.ValueKind != JsonValueKind.True);

    private static bool ChangedViewSetting(string command, JsonElement current,
        JsonElement? prior)
    {
        var field = command switch
        {
            "view.grid" => "showGrid",
            "view.perspective" => "perspective",
            "view.visual_style" => "visualStyle",
            "view.ground_shadow" => "groundShadow",
            "view.navigation_bar" => "showNavigationBar",
            _ => null
        };
        if (field is null || prior is not { ValueKind: JsonValueKind.Object } before ||
            !before.TryGetProperty("ui", out var oldUi) || oldUi.ValueKind != JsonValueKind.Object ||
            !current.TryGetProperty("ui", out var newUi) || newUi.ValueKind != JsonValueKind.Object ||
            !oldUi.TryGetProperty(field, out var oldValue) ||
            !newUi.TryGetProperty(field, out var newValue)) return false;
        return oldValue.GetRawText() != newValue.GetRawText();
    }

    public async Task<AppCommandOutcome> SendViewAsync(string view,
        CancellationToken cancellationToken)
    {
        if (view is not ("front" or "back" or "left" or "right" or "top" or
            "bottom" or "iso" or "fit")) return AppCommandOutcome.Unavailable;
        var inspection = await RequestAsync("ui.inspect", new { }, cancellationToken)
            .ConfigureAwait(false);
        if (inspection.Outcome != AppCommandOutcome.Accepted || inspection.Result is not { } result ||
            result.ValueKind != JsonValueKind.Object ||
            !result.TryGetProperty("camera", out var camera) || camera.ValueKind != JsonValueKind.Object)
            return inspection.Outcome == AppCommandOutcome.Accepted
                ? AppCommandOutcome.Failed : inspection.Outcome;
        // view.navigate returns a camera that SolidCraft animates while fitting
        // the model. Canonical directions are interpreted in its design frame.
        object navigation = view switch
        {
            "fit" => new { camera, action = "fit", fit = true },
            "iso" => new { camera, action = "home", fit = true },
            _ => new { camera, direction = DirectionForView(view), fit = true }
        };
        var reply = await RequestAsync("engine.execute", new
        {
            command = "view.navigate",
            @params = navigation
        }, cancellationToken).ConfigureAwait(false);
        return reply.Outcome;
    }

    internal static int[] DirectionForView(string view) => view switch
    {
        "front" => [0, -1, 0],
        "back" => [0, 1, 0],
        "left" => [-1, 0, 0],
        "right" => [1, 0, 0],
        "top" => [0, 0, 1],
        "bottom" => [0, 0, -1],
        _ => throw new ArgumentOutOfRangeException(nameof(view))
    };

    public async Task<AppCommandOutcome> RollQuarterTurnAsync(bool clockwise,
        CancellationToken cancellationToken)
    {
        var inspection = await RequestAsync("ui.inspect", new { }, cancellationToken)
            .ConfigureAwait(false);
        if (inspection.Outcome != AppCommandOutcome.Accepted || inspection.Result is not { } result ||
            result.ValueKind != JsonValueKind.Object ||
            !result.TryGetProperty("camera", out var camera) || camera.ValueKind != JsonValueKind.Object ||
            !camera.TryGetProperty("roll", out var rollValue) ||
            rollValue.ValueKind != JsonValueKind.Number ||
            !rollValue.TryGetDouble(out var roll) || !double.IsFinite(roll))
            return inspection.Outcome == AppCommandOutcome.Accepted
                ? AppCommandOutcome.Failed : inspection.Outcome;
        // The registered view.navigate command produces an exact quarter-turn.
        // SolidCraft's control host animates its returned camera and framing.
        var reply = await RequestAsync("engine.execute", new
        {
            command = "view.navigate",
            @params = new { camera, action = clockwise ? "clockwise" : "counterclockwise", fit = true }
        }, cancellationToken).ConfigureAwait(false);
        return reply.Outcome;
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (_active)
            {
                var reply = await RequestAsync("ui.inspect", new { }, token)
                    .ConfigureAwait(false);
                SetAvailable(reply.Outcome == AppCommandOutcome.Accepted);
                SetContext(_active && reply.Outcome == AppCommandOutcome.Accepted &&
                    reply.Result is { } result ? ContextFromInspection(result) : string.Empty);
            }
            try { await Task.Delay(_pollInterval, token).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private void SetAvailable(bool available)
    {
        if (_available == available) return;
        _available = available;
        ConnectionChanged?.Invoke();
    }

    private void SetContext(string context)
    {
        if (string.Equals(Context, context, StringComparison.Ordinal)) return;
        Volatile.Write(ref _context, context);
        ContextChanged?.Invoke(context);
    }

    private async Task<ControlReply> RequestAsync(string method, object parameters,
        CancellationToken cancellationToken)
    {
        var sent = false;
        try
        {
            var portText = File.ReadAllText(Path.Combine(_controlDirectory, "current.port")).Trim();
            if (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture,
                    out var port) || port is < 1 or > 65535)
                return new(AppCommandOutcome.Unavailable, null);
            var token = File.ReadAllText(Path.Combine(_controlDirectory,
                port.ToString(CultureInfo.InvariantCulture) + ".token")).Trim();
            if (token.Length < 32 || !token.All(Uri.IsHexDigit))
                return new(AppCommandOutcome.Unavailable, null);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,
                _stop.Token);
            timeout.CancelAfter(_requestTimeout);
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token)
                .ConfigureAwait(false);
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, new UTF8Encoding(false), leaveOpen: true);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true)
                { AutoFlush = true };
            var request = JsonSerializer.Serialize(new { id = 1, method,
                @params = parameters, token });
            await writer.WriteLineAsync(request.AsMemory(), timeout.Token).ConfigureAwait(false);
            sent = true;
            var line = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
            if (line is null) return new(AppCommandOutcome.Unconfirmed, null);
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True)
                return new(AppCommandOutcome.Failed, null);
            if (!root.TryGetProperty("result", out var result))
                return new(AppCommandOutcome.Unconfirmed, null);
            return new(AppCommandOutcome.Accepted, result.Clone());
        }
        catch (Exception ex) when (ex is IOException or SocketException or
            UnauthorizedAccessException or OperationCanceledException or
            ObjectDisposedException or JsonException)
        {
            return new(sent ? AppCommandOutcome.Unconfirmed : AppCommandOutcome.Unavailable, null);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        if (_pollTask is not null)
        {
            try { await _pollTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        _stop.Dispose();
    }

    private readonly record struct ControlReply(AppCommandOutcome Outcome, JsonElement? Result);
}
