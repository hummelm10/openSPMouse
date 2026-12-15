namespace OpenSPMouse.App.Hardware;

/// <summary>Scales RGB565 pixel values when the LCD firmware does not visibly apply backlight levels.</summary>
public static class LcdPixelDimming
{
    public static byte[] Scale(ReadOnlySpan<byte> rgb565, byte percent)
    {
        if (percent > 100)
            throw new ArgumentOutOfRangeException(nameof(percent), "Brightness must be 0-100.");
        if ((rgb565.Length & 1) != 0)
            throw new ArgumentException("RGB565 data must contain whole pixels.", nameof(rgb565));

        byte[] scaled = new byte[rgb565.Length];
        if (percent == 100)
        {
            rgb565.CopyTo(scaled);
            return scaled;
        }
        if (percent == 0)
            return scaled;

        for (int i = 0; i < rgb565.Length; i += 2)
        {
            int pixel = rgb565[i] | rgb565[i + 1] << 8;
            int red = ScaleChannel((pixel >> 11) & 31, percent);
            int green = ScaleChannel((pixel >> 5) & 63, percent);
            int blue = ScaleChannel(pixel & 31, percent);
            int dimmed = red << 11 | green << 5 | blue;
            scaled[i] = (byte)dimmed;
            scaled[i + 1] = (byte)(dimmed >> 8);
        }
        return scaled;
    }

    private static int ScaleChannel(int value, int percent) => (value * percent + 50) / 100;
}
