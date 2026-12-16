using System.Windows.Media.Imaging;
using System.Windows.Media;
using OpenSPMouse.App.Hardware;

namespace OpenSPMouse.App;

internal enum LcdPictureTransitionKind
{
    Fade,
    Wipe,
    Dissolve
}

/// <summary>
/// Blends already rendered RGB565 LCD frames. The host schedules each step;
/// this class never waits or writes to the device.
/// </summary>
internal static class LcdPictureTransition
{
    private const int Width = SpacePilotProDisplay.Width;
    private const int Height = SpacePilotProDisplay.Height;
    private const int PixelCount = Width * Height;

    public static LcdPictureTransitionKind PickRandom(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return (LcdPictureTransitionKind)random.Next(3);
    }

    /// <param name="progress">A value from zero (old frame) to one (new frame).</param>
    /// <param name="seed">Keeps a dissolve pattern stable throughout a transition.</param>
    public static byte[] Blend(ReadOnlySpan<byte> from, ReadOnlySpan<byte> to,
        LcdPictureTransitionKind kind, double progress, int seed = 0)
    {
        if (from.Length != SpacePilotProDisplay.Rgb565Bytes ||
            to.Length != SpacePilotProDisplay.Rgb565Bytes)
            throw new ArgumentException("A transition requires two full LCD RGB565 frames.");
        if (!double.IsFinite(progress) || progress < 0 || progress > 1)
            throw new ArgumentOutOfRangeException(nameof(progress));
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));

        if (progress == 0) return from.ToArray();
        if (progress == 1) return to.ToArray();

        var result = new byte[SpacePilotProDisplay.Rgb565Bytes];
        var weight = (int)Math.Round(progress * 256, MidpointRounding.AwayFromZero);
        var wipeColumns = (int)Math.Floor(progress * Width);
        var dissolveThreshold = (uint)(progress * uint.MaxValue);
        for (var pixel = 0; pixel < PixelCount; pixel++)
        {
            var offset = pixel * 2;
            var oldColor = (ushort)(from[offset] | from[offset + 1] << 8);
            var newColor = (ushort)(to[offset] | to[offset + 1] << 8);
            ushort blended;
            switch (kind)
            {
                case LcdPictureTransitionKind.Fade:
                    blended = Fade(oldColor, newColor, weight);
                    break;
                case LcdPictureTransitionKind.Wipe:
                    var column = pixel % Width;
                    var revealed = (seed & 1) == 0
                        ? column < wipeColumns : column >= Width - wipeColumns;
                    blended = revealed ? newColor : oldColor;
                    break;
                default:
                    blended = Hash((uint)pixel ^ (uint)seed) <= dissolveThreshold
                        ? newColor : oldColor;
                    break;
            }
            result[offset] = (byte)blended;
            result[offset + 1] = (byte)(blended >> 8);
        }
        return result;
    }

    public static BitmapSource CreatePreview(byte[] rgb565)
    {
        ArgumentNullException.ThrowIfNull(rgb565);
        if (rgb565.Length != SpacePilotProDisplay.Rgb565Bytes)
            throw new ArgumentException("A preview requires a full LCD RGB565 frame.",
                nameof(rgb565));
        var bitmap = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgr565,
            null, rgb565, Width * 2);
        bitmap.Freeze();
        return bitmap;
    }

    private static ushort Fade(ushort from, ushort to, int weight)
    {
        var inverse = 256 - weight;
        var red = (((from >> 11) * inverse + (to >> 11) * weight + 128) >> 8) & 0x1f;
        var green = ((((from >> 5) & 0x3f) * inverse +
                      ((to >> 5) & 0x3f) * weight + 128) >> 8) & 0x3f;
        var blue = (((from & 0x1f) * inverse + (to & 0x1f) * weight + 128) >> 8) & 0x1f;
        return (ushort)((red << 11) | (green << 5) | blue);
    }

    private static uint Hash(uint value)
    {
        value ^= value >> 16;
        value *= 0x7feb352d;
        value ^= value >> 15;
        value *= 0x846ca68b;
        value ^= value >> 16;
        return value;
    }
}
