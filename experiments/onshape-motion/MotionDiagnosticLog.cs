using System.IO;

namespace OpenSPMouse.OnshapeMotion;

/// <summary>
/// Small local run log with only gate states and counters. Never writes a URL,
/// browser title, document ID, pointer position, or raw device report.
/// </summary>
internal sealed class MotionDiagnosticLog : IDisposable
{
    private readonly StreamWriter _writer;
    private string? _lastState;
    private TimeSpan _lastAt = TimeSpan.MinValue;

    public string Path { get; }

    public MotionDiagnosticLog()
    {
        var directory = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenSPMouse", "diagnostics");
        Directory.CreateDirectory(directory);
        Path = System.IO.Path.Combine(directory, "onshape-motion-last-run.log");
        _writer = new StreamWriter(new FileStream(Path, FileMode.Create,
            FileAccess.Write, FileShare.Read)) { AutoFlush = true };
    }

    public void Write(TimeSpan now, string state, int frames, int dragStarts,
        int moves, int wheels, HookCounters hooks = default, bool force = false)
    {
        if (!force && state == _lastState && now - _lastAt < TimeSpan.FromSeconds(2))
            return;
        _lastState = state;
        _lastAt = now;
        _writer.WriteLine($"t={now.TotalSeconds:F2}s {state} " +
                          $"frames={frames} drags={dragStarts} moves={moves} wheels={wheels} " +
                          $"humanMove={hooks.HumanMoves} humanClick={hooks.HumanClicks} " +
                          $"humanWheel={hooks.HumanWheels} switchKey={hooks.HumanSwitchKeys} " +
                          $"injectedMouse={hooks.InjectedMouse} " +
                          $"injectedKeyboard={hooks.InjectedKeyboard}");
    }

    public void Dispose() => _writer.Dispose();
}
