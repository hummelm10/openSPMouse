using System.Diagnostics;
using System.Windows.Threading;
using OpenSPMouse.App.Hardware;
using OpenSPMouse.App.Integrations;
using OpenSPMouse.Core;
using OpenSPMouse.OnshapeMotion;

internal static class Program
{
    // A live check caused pointer drift and an apparent click. Keep the source
    // available for analysis, but prevent another injection run until the
    // gesture design changes and is reviewed.
    private const bool LiveInjectionEnabled = false;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--help", StringComparer.OrdinalIgnoreCase))
        {
            Console.WriteLine("Onshape motion experiment [--seconds=N] [--config=path]");
            Console.WriteLine("Dry-run only. --inject is disabled after a failed physical test.");
            return 0;
        }
        if (args.Any(arg => !arg.Equals("--inject", StringComparison.OrdinalIgnoreCase) &&
                            !arg.StartsWith("--seconds=", StringComparison.OrdinalIgnoreCase) &&
                            !arg.StartsWith("--config=", StringComparison.OrdinalIgnoreCase)))
        {
            Console.Error.WriteLine("Unknown argument. Use --help.");
            return 2;
        }

        try
        {
            var inject = args.Contains("--inject", StringComparer.OrdinalIgnoreCase);
            if (inject && !LiveInjectionEnabled)
            {
                Console.Error.WriteLine("Live Onshape mouse injection is disabled after an unsuccessful physical test. Run without --inject for diagnostics.");
                return 3;
            }
            var secondsArg = args.FirstOrDefault(arg =>
                arg.StartsWith("--seconds=", StringComparison.OrdinalIgnoreCase));
            var seconds = secondsArg is null ? (inject ? 45 : 20) : int.Parse(secondsArg[10..]);
            if (seconds is < 1 or > 60)
                throw new ArgumentOutOfRangeException(nameof(args),
                    "The run must be from 1 to 60 seconds.");
            var configArg = args.FirstOrDefault(arg =>
                arg.StartsWith("--config=", StringComparison.OrdinalIgnoreCase));
            var options = MotionOptions.Load(configArg?[9..]);
            if (inject)
            {
                Console.WriteLine("Live mouse input is OFF. Save work and hover the Onshape model.");
                Console.WriteLine("Press Enter to arm for at most " + seconds +
                    " seconds, or Ctrl+C to cancel. Press Esc to stop immediately.");
                if (Console.ReadLine() is null) return 1;
                Console.WriteLine("Focus the disposable Onshape viewport during this countdown.");
                for (var remaining = 3; remaining > 0; remaining--)
                {
                    Console.WriteLine("Arming in " + remaining + "...");
                    Thread.Sleep(1000);
                }
            }
            else Console.WriteLine("Dry-run only: no mouse input will be sent.");

            using var input = new SpacePilotProInput();
            using var browser = new BrowserTabSignalMonitor();
            using var diagnostics = new MotionDiagnosticLog();
            using var liveSink = inject ? new Win32MouseGestureSink() : null;
            Console.WriteLine("Motion diagnostics: " + diagnostics.Path);
            var sink = (IMouseGestureSink?)liveSink ?? new LoggingGestureSink();
            var engine = new MotionGestureEngine(sink, options);
            var clock = Stopwatch.StartNew();
            var duration = TimeSpan.FromSeconds(seconds);
            var dispatcher = Dispatcher.CurrentDispatcher;
            var receivedFrames = 0;
            var currentFrame = MotionFrame.Zero;
            var ready = false;
            browser.Start();
            input.MotionReceived += frame =>
            {
                receivedFrames++;
                currentFrame = frame;
                engine.UpdateMotion(frame, clock.Elapsed);
                if (frame.IsZero) liveSink?.AllowPointerAfterCapRest();
            };
            input.ConnectionChanged += connected =>
            {
                if (!connected)
                {
                    ready = false;
                    currentFrame = MotionFrame.Zero;
                    engine.UpdateMotion(MotionFrame.Zero, clock.Elapsed);
                    try { engine.SuspendUntilRest(); }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine("Device release retry pending: " + ex.Message);
                    }
                }
            };
            input.Start();
            diagnostics.Write(clock.Elapsed,
                $"started input={(input.IsConnected ? "connected" : "waiting")} " +
                $"mode={(inject ? "inject" : "dry-run")}", receivedFrames, 0, 0, 0,
                force: true);
            var timer = new DispatcherTimer(DispatcherPriority.Input, dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(16)
            };
            timer.Tick += (_, _) =>
            {
                var now = clock.Elapsed;
                if (now >= duration || (inject && Win32MouseGestureSink.EscapePressed))
                {
                    timer.Stop();
                    SafeStop(engine);
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
                    return;
                }
                try
                {
                    var browserForeground = Win32MouseGestureSink.TryForegroundBrowser(
                        out var window, out var executable);
                    var onshape = browserForeground &&
                        string.Equals(browser.VerifiedOrigin(window, executable,
                                TimeSpan.FromSeconds(2.2)),
                            "https://cad.onshape.com", StringComparison.OrdinalIgnoreCase);
                    var capAtRest = CapAtRest(currentFrame, options.DeadZone);
                    if (inject && capAtRest) liveSink!.AllowPointerAfterCapRest();
                    var pointer = !inject || (onshape && liveSink!.PointerAvailable(window));
                    if (!ready)
                    {
                        SafeStop(engine);
                        if (onshape && pointer && input.IsConnected && capAtRest)
                        {
                            engine.Tick(now, true, true);
                            ready = !engine.RequiresRest;
                            if (ready)
                                diagnostics.Write(now, "READY: target and pointer verified; cap at rest",
                                    receivedFrames, liveSink?.DragStarts ?? 0,
                                    liveSink?.Moves ?? 0, liveSink?.Wheels ?? 0,
                                    liveSink?.HookCounters ?? default, force: true);
                        }
                    }
                    else
                    {
                        engine.Tick(now, onshape && input.IsConnected, pointer);
                        if (!onshape || !pointer || !input.IsConnected) ready = false;
                    }
                    var status = $"gate={engine.GateState} " +
                        $"phase={(ready ? "ready" : capAtRest ? "awaiting-target" : "awaiting-cap-rest")} " +
                        $"foreground={(browserForeground ? "browser" : "other")} " +
                        $"site={(onshape ? "verified" : "unverified")} " +
                        $"pointer={(inject ? liveSink!.BlockReason : PointerBlockReason.None)} " +
                        $"restRequired={engine.RequiresRest} " +
                        $"input={(input.IsConnected ? "connected" : "waiting")}";
                    diagnostics.Write(now, status, receivedFrames,
                        liveSink?.DragStarts ?? 0, liveSink?.Moves ?? 0,
                        liveSink?.Wheels ?? 0,
                        liveSink?.HookCounters ?? default);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("Motion stopped: " + ex.Message);
                    diagnostics.Write(now, "error=" + ex.GetType().Name,
                        receivedFrames, liveSink?.DragStarts ?? 0,
                        liveSink?.Moves ?? 0, liveSink?.Wheels ?? 0,
                        liveSink?.HookCounters ?? default, force: true);
                    timer.Stop();
                    SafeStop(engine);
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
                }
            };
            Console.CancelKeyPress += (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                dispatcher.BeginInvoke(() =>
                {
                    timer.Stop();
                    SafeStop(engine);
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
                });
            };
            timer.Start();
            try { Dispatcher.Run(); }
            finally
            {
                timer.Stop();
                SafeStop(engine);
                diagnostics.Write(clock.Elapsed, "stopped", receivedFrames,
                    liveSink?.DragStarts ?? 0, liveSink?.Moves ?? 0,
                    liveSink?.Wheels ?? 0, liveSink?.HookCounters ?? default,
                    force: true);
            }
            Console.WriteLine("Experiment stopped; injected drag release attempted.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static void SafeStop(MotionGestureEngine engine)
    {
        try { engine.Stop(); }
        catch (Exception ex) { Console.Error.WriteLine("Release retry pending: " + ex.Message); }
    }

    private static bool CapAtRest(MotionFrame frame, double deadZone) =>
        Math.Abs(frame.Tx) <= deadZone && Math.Abs(frame.Ty) <= deadZone &&
        Math.Abs(frame.Tz) <= deadZone && Math.Abs(frame.Rx) <= deadZone &&
        Math.Abs(frame.Ry) <= deadZone && Math.Abs(frame.Rz) <= deadZone;
}

internal sealed class LoggingGestureSink : IMouseGestureSink
{
    public void BeginDrag(DragKind kind, MouseDragButton button) =>
        Console.WriteLine($"{kind} with {button} drag");
    public void Move(int dx, int dy) => Console.WriteLine($"  move {dx}, {dy}");
    public void Wheel(int delta) => Console.WriteLine($"  wheel {delta}");
    public void ReleaseAll() => Console.WriteLine("  release");
}
