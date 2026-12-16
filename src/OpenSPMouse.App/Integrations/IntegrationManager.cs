using System.IO;
using System.Net.Sockets;
using OpenSPMouse.Core;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App.Integrations;

public enum AppCommandOutcome { Unavailable, Sent, Accepted, Failed, Unconfirmed }

/// <summary>Routes calibrated input to a supported application's native navigation bridge.</summary>
public sealed class IntegrationManager : IAsyncDisposable
{
    private readonly SolidCraftBridge _solidCraft = new();
    private readonly SolidCraftControlClient _solidCraftControl = new();
    private readonly FusionBridge _fusion = new();
    private readonly MitCadMcpBridge _mitCad = new();
    private readonly object _gate = new();
    private IntegrationTarget _target;
    private bool _started;
    private MitCadNavigationMode _mitCadNavigationMode = MitCadNavigationMode.NativeDevice;
    private string? _solidCraftStartError;
    private string? _fusionStartError;

    public event Action<string>? StatusChanged;
    public event Action<string>? ActiveContextChanged;

    public bool FusionConnected => _fusion.IsConnected;

    public string ActiveContext
    {
        get { lock (_gate) return _target switch
        {
            IntegrationTarget.Fusion => _fusion.Context,
            IntegrationTarget.MitCad when _mitCadNavigationMode == MitCadNavigationMode.OpenSPMouseBridge
                => _mitCad.Context,
            IntegrationTarget.SolidCraft => _solidCraftControl.Context,
            _ => string.Empty
        }; }
    }

    public string CommandTargetName
    {
        get { lock (_gate) return _target switch
        {
            IntegrationTarget.Fusion => "Fusion",
            IntegrationTarget.MitCad => "MitCad",
            IntegrationTarget.SolidCraft => "SolidCraft",
            _ => "Application"
        }; }
    }

    public string Status
    {
        get
        {
            lock (_gate)
            {
                return _target switch
                {
                    IntegrationTarget.SolidCraft => _solidCraftStartError ?? (_solidCraft.IsConnected
                        ? _solidCraftControl.IsAvailable
                            ? "SolidCraft motion and tool channels connected"
                            : "SolidCraft motion connected; enable Agents through MCP for tool mappings"
                        : "SolidCraft: enable Navigate with a device app on port 8765"),
                    IntegrationTarget.MitCad => _mitCadNavigationMode == MitCadNavigationMode.NativeDevice
                        ? "MitCad: native motion/buttons (enable its device input); OpenSPMouse mappings inactive"
                        : _mitCad.Status,
                    IntegrationTarget.Fusion => _fusionStartError ?? (_fusion.IsConnected
                        ? $"Fusion add-in connected ({FusionContextName(_fusion.Context)})"
                        : FusionAddInLocator.Inspect().Presence switch
                        {
                            FusionAddInPresence.CompleteInDefaultLocation =>
                                "Fusion add-in files found; open Fusion and enable OpenSPMouseFusion",
                            FusionAddInPresence.IncompleteInDefaultLocation =>
                                "Fusion add-in folder is incomplete; reinstall the matching add-in",
                            _ => "Fusion add-in not found in standard folders; install the matching add-in or load a custom path"
                        }),
                    _ => "Generic button profile; native 6-axis navigation is unavailable"
                };
            }
        }
    }

    internal static string FusionContextName(string context) => context switch
    {
        "fusion.sketch" or "fusion.tab.sketchtab" => "Sketch",
        "fusion.tab.solidtab" => "Solid",
        "fusion.tab.surfacetab" => "Surface",
        "fusion.tab.parameshoutertab" => "Mesh",
        "fusion.tab.formtab" => "Form",
        "fusion.tab.sheetmetaltab" => "Sheet Metal",
        "fusion.tab.plastictab" => "Plastic",
        "fusion.tab.assemblytab" => "Assembly",
        "fusion.tab.managetab" => "Manage",
        "fusion.tab.toolstab" => "Utilities",
        "fusion.tab.pcbtab" => "PCB",
        "fusion.tab.pcb3dtab" => "3D PCB",
        "fusion.tab.package3dtab" => "Package",
        "fusion.tab.basefeaturesolidtab" => "Base Feature Solid",
        "fusion.tab.basefeaturesurfacetab" => "Base Feature Surface",
        "fusion.tab.editsnapshottab" => "Position",
        "fusion.tab.parameshbasefeaturetab" => "Direct Mesh Editing",
        _ => "Design"
    };

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_started) return;
        _started = true;
        try { await _solidCraft.StartAsync(cancellationToken).ConfigureAwait(false); }
        catch (SocketException ex) { _solidCraftStartError = "SolidCraft port 8765 is unavailable: " + ex.Message; }
        try { await _fusion.StartAsync(cancellationToken).ConfigureAwait(false); }
        catch (SocketException ex) { _fusionStartError = "Fusion port 39030 is unavailable: " + ex.Message; }
        _solidCraft.ConnectionChanged += NotifyStatus;
        _solidCraftControl.ConnectionChanged += NotifyStatus;
        _solidCraftControl.ContextChanged += OnSolidCraftContextChanged;
        _fusion.ConnectionChanged += NotifyStatus;
        _fusion.ContextChanged += OnFusionContextChanged;
        _mitCad.ConnectionChanged += NotifyStatus;
        _mitCad.ContextChanged += OnMitCadContextChanged;
        NotifyStatus();
    }

    public void SetActiveProcess(string? processName)
    {
        var normalized = Path.GetFileNameWithoutExtension(processName ?? "").ToLowerInvariant();
        var next = normalized switch
        {
            var p when p.Contains("solidcraft", StringComparison.Ordinal) => IntegrationTarget.SolidCraft,
            var p when p.Contains("mitcad", StringComparison.Ordinal) => IntegrationTarget.MitCad,
            var p when p.Contains("fusion", StringComparison.Ordinal) => IntegrationTarget.Fusion,
            _ => IntegrationTarget.Generic
        };
        lock (_gate)
        {
            if (next == _target) return;
            _solidCraft.UpdateMotion(MotionFrame.Zero);
            _fusion.UpdateMotion(MotionFrame.Zero);
            _mitCad.UpdateMotion(MotionFrame.Zero);
            _target = next;
            _solidCraftControl.SetActive(next == IntegrationTarget.SolidCraft);
            _mitCad.SetActive(next == IntegrationTarget.MitCad &&
                _mitCadNavigationMode == MitCadNavigationMode.OpenSPMouseBridge);
        }
        NotifyStatus();
        ActiveContextChanged?.Invoke(ActiveContext);
    }

    public void SetMitCadNavigationMode(MitCadNavigationMode mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        lock (_gate)
        {
            if (_mitCadNavigationMode == mode) return;
            _mitCadNavigationMode = mode;
            // End a previous MCP stream before MitCad resumes direct device input.
            _mitCad.UpdateMotion(MotionFrame.Zero);
            _mitCad.SetActive(_target == IntegrationTarget.MitCad &&
                mode == MitCadNavigationMode.OpenSPMouseBridge);
        }
        NotifyStatus();
        ActiveContextChanged?.Invoke(ActiveContext);
    }

    internal static MotionFrame MitCadMotion(MitCadNavigationMode mode, MotionFrame frame) =>
        mode == MitCadNavigationMode.OpenSPMouseBridge ? frame : MotionFrame.Zero;

    public void UpdateMotion(MotionFrame frame)
    {
        IntegrationTarget target;
        MitCadNavigationMode mitCadMode;
        lock (_gate)
        {
            target = _target;
            mitCadMode = _mitCadNavigationMode;
        }
        switch (target)
        {
            case IntegrationTarget.SolidCraft: _solidCraft.UpdateMotion(frame); break;
            case IntegrationTarget.MitCad: _mitCad.UpdateMotion(MitCadMotion(mitCadMode, frame)); break;
            case IntegrationTarget.Fusion: _fusion.UpdateMotion(frame); break;
        }
    }

    /// <summary>Forward a physical button only when no OpenSPMouse action is assigned.</summary>
    public void ForwardButton(ButtonEvent button)
    {
        if (_target == IntegrationTarget.SolidCraft) _solidCraft.ForwardButton(button);
    }

    public async Task<AppCommandOutcome> ExecuteAppCommandAsync(string command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command)) return AppCommandOutcome.Unavailable;
        return _target switch
        {
            IntegrationTarget.SolidCraft => await ExecuteSolidCraftCommandAsync(command,
                cancellationToken).ConfigureAwait(false),
            IntegrationTarget.MitCad => _mitCadNavigationMode == MitCadNavigationMode.OpenSPMouseBridge
                ? SentOrUnavailable(await _mitCad.ExecuteCommandAsync(command, cancellationToken)
                    .ConfigureAwait(false))
                : AppCommandOutcome.Unavailable,
            IntegrationTarget.Fusion => await _fusion.SendCommandAsync(command, cancellationToken).ConfigureAwait(false),
            _ => AppCommandOutcome.Unavailable
        };
    }

    private static AppCommandOutcome SentOrUnavailable(bool sent) =>
        sent ? AppCommandOutcome.Sent : AppCommandOutcome.Unavailable;

    private async Task<AppCommandOutcome> ExecuteSolidCraftCommandAsync(string command,
        CancellationToken cancellationToken)
    {
        var id = command.Trim().ToLowerInvariant();
        if (id is "view:roll90" or "view.roll90" or "roll90")
            return await _solidCraftControl.RollQuarterTurnAsync(true, cancellationToken)
                .ConfigureAwait(false);
        if (id is "view:roll90-ccw" or "view.roll90-ccw" or "roll90-ccw")
            return await _solidCraftControl.RollQuarterTurnAsync(false, cancellationToken)
                .ConfigureAwait(false);
        if (id.StartsWith("view:", StringComparison.Ordinal) ||
            id.StartsWith("view.", StringComparison.Ordinal)) id = id[5..];
        if (id is "front" or "back" or "left" or "right" or "top" or
            "bottom" or "iso" or "fit")
        {
            var outcome = await _solidCraftControl.SendViewAsync(id, cancellationToken)
                .ConfigureAwait(false);
            return outcome == AppCommandOutcome.Unavailable
                ? SentOrUnavailable(_solidCraft.SendView(id)) : outcome;
        }
        return await _solidCraftControl.StartToolAsync(id, cancellationToken)
            .ConfigureAwait(false);
    }

    private void NotifyStatus() => StatusChanged?.Invoke(Status);

    private void OnFusionContextChanged(string _)
    {
        NotifyStatus();
        ActiveContextChanged?.Invoke(ActiveContext);
    }

    private void OnSolidCraftContextChanged(string _)
    {
        NotifyStatus();
        ActiveContextChanged?.Invoke(ActiveContext);
    }

    private void OnMitCadContextChanged(string _)
    {
        NotifyStatus();
        ActiveContextChanged?.Invoke(ActiveContext);
    }

    public async ValueTask DisposeAsync()
    {
        _solidCraft.ConnectionChanged -= NotifyStatus;
        _solidCraftControl.ConnectionChanged -= NotifyStatus;
        _solidCraftControl.ContextChanged -= OnSolidCraftContextChanged;
        _fusion.ConnectionChanged -= NotifyStatus;
        _fusion.ContextChanged -= OnFusionContextChanged;
        _mitCad.ConnectionChanged -= NotifyStatus;
        _mitCad.ContextChanged -= OnMitCadContextChanged;
        await _solidCraft.DisposeAsync().ConfigureAwait(false);
        await _solidCraftControl.DisposeAsync().ConfigureAwait(false);
        await _fusion.DisposeAsync().ConfigureAwait(false);
        await _mitCad.DisposeAsync().ConfigureAwait(false);
    }

    private enum IntegrationTarget { Generic, SolidCraft, MitCad, Fusion }
}
