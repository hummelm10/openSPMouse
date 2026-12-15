using OpenSPMouse.App.Hardware;

using var display = new SpacePilotProDisplay();
Console.WriteLine($"WinUSB LCD connected: {display.TryOpen()}");
Console.WriteLine($"Discovery error: {display.LastError ?? "none"}");
if (!display.IsConnected) return 1;

if (args.Length == 2 && args[0].Equals("--brightness-test", StringComparison.OrdinalIgnoreCase)
    && int.TryParse(args[1], out int holdSeconds) && holdSeconds is >= 1 and <= 60)
{
    // Keep one WinUSB session open through the observation interval.
    // Always restore the requested baseline before exiting.
    try
    {
        await display.SetBrightnessAsync(0);
        Console.WriteLine($"{DateTimeOffset.Now:O} Brightness 0 transfer: OK; holding for {holdSeconds} seconds");
        await Task.Delay(TimeSpan.FromSeconds(holdSeconds));
    }
    finally
    {
        await display.SetBrightnessAsync(70);
        Console.WriteLine($"{DateTimeOffset.Now:O} Brightness 70 restore transfer: OK");
    }
    return 0;
}

if (args.Length == 2 && args[0].Equals("--brightness", StringComparison.OrdinalIgnoreCase)
    && byte.TryParse(args[1], out byte requestedBrightness))
{
    await display.SetBrightnessAsync(requestedBrightness);
    Console.WriteLine($"Brightness transfer to {requestedBrightness}: OK");
    return 0;
}

if (args.Contains("--keys", StringComparer.OrdinalIgnoreCase))
{
    int previous = -1;
    int changes = 0;
    display.BezelMaskChanged += mask =>
    {
        if (Interlocked.Exchange(ref previous, mask) != mask)
        {
            Interlocked.Increment(ref changes);
            Console.WriteLine($"Bezel mask: 0x{mask:X4}");
        }
    };
    Console.WriteLine("Reading bezel keys for 15 seconds...");
    await Task.Delay(TimeSpan.FromSeconds(15));
    Console.WriteLine($"Mask changes: {changes}; connected: {display.IsConnected}; error: {display.LastError ?? "none"}");
    return 0;
}

try
{
    await display.SetBrightnessAsync(70);
    Console.WriteLine("Brightness transfer: OK");
    var pixels = new byte[SpacePilotProDisplay.Rgb565Bytes];
    for (var y = 0; y < SpacePilotProDisplay.Height; y++)
    {
        for (var x = 0; x < SpacePilotProDisplay.Width; x++)
        {
            ushort color = (ushort)(x < SpacePilotProDisplay.Width / 2 ? 0xF800 : 0x07E0);
            var offset = (y * SpacePilotProDisplay.Width + x) * 2;
            pixels[offset] = (byte)color;
            pixels[offset + 1] = (byte)(color >> 8);
        }
    }
    await display.WriteFrameAsync(pixels);
    Console.WriteLine("Frame transfer: OK (left red, right green test frame)");
}
catch (Exception error)
{
    Console.WriteLine("LCD error: " + error);
    return 2;
}
return 0;
