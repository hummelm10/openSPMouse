using System.Diagnostics;
using System.Windows.Threading;
using OpenSPMouse.App.Hardware;
using OpenSPMouse.App.Integrations;
using OpenSPMouse.Core;
using OpenSPMouse.OnshapeMotion;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--help", StringComparer.OrdinalIgnoreCase))
        {
            Console.WriteLine("Onshape motion experiment [--inject] [--seconds=20] [--config=path]");
            Console.WriteLine("Default is dry-run. --inject requires Enter before any mouse input.");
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
            }
            else Console.WriteLine("Dry-run only: no mouse input will be sent.");

            using var input = new SpacePilotProInput();
            using var browser = new BrowserTabSignalMonitor();
            using var liveSink = inject ? new Win32MouseGestureSink() : null;
            var sink = (IMouseGestureSink?)liveSink ?? new LoggingGestureSink();
            var engine = new MotionGestureEngine(sink, options);
            var clock = Stopwatch.StartNew();
            var duration = TimeSpan.FromSeconds(seconds);
            var dispatcher = Dispatcher.CurrentDispatcher;
            browser.Start();
            input.MotionReceived += frame =>
            {
                engine.UpdateMotion(frame, clock.Elapsed);
                if (frame.IsZero) liveSink?.AllowPointerAfterCapRest();
            };
            input.ConnectionChanged += connected =>
            {
                if (!connected)
                {
                    engine.UpdateMotion(MotionFrame.Zero, clock.Elapsed);
                    try { engine.SuspendUntilRest(); }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine("Device release retry pending: " + ex.Message);
                    }
                }
            };
            input.Start();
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
                    var pointer = !inject || (onshape && liveSink!.PointerAvailable(window));
                    engine.Tick(now, onshape, pointer);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("Motion stopped: " + ex.Message);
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
}

internal sealed class LoggingGestureSink : IMouseGestureSink
{
    public void BeginDrag(DragKind kind, MouseDragButton button) =>
        Console.WriteLine($"{kind} with {button} drag");
    public void Move(int dx, int dy) => Console.WriteLine($"  move {dx}, {dy}");
    public void Wheel(int delta) => Console.WriteLine($"  wheel {delta}");
    public void ReleaseAll() => Console.WriteLine("  release");
}
