using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Threading;
using OpenSPMouse.App.Hardware;
using OpenSPMouse.Core;

internal static class Program
{
    private static readonly string[] AxisNames = ["Tx", "Ty", "Tz", "Rx", "Ry", "Rz"];

    [STAThread]
    private static void Main()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "local-data"));
        Directory.CreateDirectory(root);
        string output = Path.Combine(root, $"hardware-capture-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
        var began = DateTimeOffset.Now;
        var lines = new List<string>();
        var down = new HashSet<int>();
        var up = new HashSet<int>();
        var minimum = Enumerable.Repeat(double.PositiveInfinity, 6).ToArray();
        var maximum = Enumerable.Repeat(double.NegativeInfinity, 6).ToArray();
        int motionFrames = 0;
        int movingFrames = 0;
        int restFrames = 0;

        using var input = new SpacePilotProInput();
        input.ConnectionChanged += connected => lines.Add($"{Elapsed(began)} connection {(connected ? "on" : "off")}");
        input.ButtonChanged += button =>
        {
            if (button.Down) down.Add(button.Key);
            else up.Add(button.Key);
            lines.Add($"{Elapsed(began)} key {button.Key} {(button.Down ? "down" : "up")}");
        };
        input.MotionReceived += frame =>
        {
            motionFrames++;
            if (frame.IsZero) restFrames++;
            else movingFrames++;
            double[] values = [frame.Tx, frame.Ty, frame.Tz, frame.Rx, frame.Ry, frame.Rz];
            for (int i = 0; i < values.Length; i++)
            {
                minimum[i] = Math.Min(minimum[i], values[i]);
                maximum[i] = Math.Max(maximum[i], values[i]);
            }
        };

        input.Start();
        bool initiallyConnected = input.IsConnected;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            input.Stop();
            var summary = new StringBuilder();
            summary.AppendLine("OpenSPMouse SpacePilot Pro HID capture");
            summary.AppendLine($"Started: {began:O}");
            summary.AppendLine("Duration: 15 seconds");
            summary.AppendLine($"Initially connected: {initiallyConnected}");
            summary.AppendLine($"Motion frames: {motionFrames}; moving: {movingFrames}; rest: {restFrames}");
            summary.AppendLine("Axis extrema are normalized using the provisional 350-unit parser scale:");
            for (int i = 0; i < AxisNames.Length; i++)
            {
                string low = double.IsPositiveInfinity(minimum[i]) ? "none" : minimum[i].ToString("F4", CultureInfo.InvariantCulture);
                string high = double.IsNegativeInfinity(maximum[i]) ? "none" : maximum[i].ToString("F4", CultureInfo.InvariantCulture);
                summary.AppendLine($"  {AxisNames[i]}: min {low}, max {high}");
            }
            summary.AppendLine($"Distinct key down IDs: {string.Join(", ", down.Order())}");
            summary.AppendLine($"Distinct key up IDs: {string.Join(", ", up.Order())}");
            summary.AppendLine("Events:");
            foreach (string line in lines) summary.AppendLine("  " + line);
            File.WriteAllText(output, summary.ToString());
            Console.WriteLine($"Capture saved: {output}");
            Console.WriteLine($"Moving frames: {movingFrames}; key IDs: {string.Join(", ", down.Order())}");
            Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
        };
        timer.Start();
        Console.WriteLine("Recording HID input for 15 seconds. This tool only reads the device.");
        Dispatcher.Run();
    }

    private static string Elapsed(DateTimeOffset began) =>
        (DateTimeOffset.Now - began).TotalSeconds.ToString("F2", CultureInfo.InvariantCulture) + "s";
}
