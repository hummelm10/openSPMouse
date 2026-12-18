using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenSPMouse.App.Hardware;
using OpenSPMouse.Core.Display;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FlowDirection = System.Windows.FlowDirection;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace OpenSPMouse.App;

/// <summary>
/// Renders the LCD applets without reading files, tracking the foreground app,
/// or writing to USB. A caller supplies decoded pictures and serializes the
/// returned RGB565 frame with the existing display refresh path.
/// </summary>
internal static class LcdAppletRenderer
{
    public const int Width = SpacePilotProDisplay.Width;
    public const int Height = SpacePilotProDisplay.Height;

    private static readonly Color Background = Color.FromRgb(11, 21, 34);
    private static readonly Color Panel = Color.FromRgb(21, 39, 57);
    private static readonly Color Cyan = Color.FromRgb(111, 205, 254);
    private static readonly Color Muted = Color.FromRgb(178, 203, 222);
    private static readonly Lazy<BitmapSource> StoppedBrandMark = new(LoadBrandMark);

    // Every picture and clock content element moves with its page. These small
    // shifts avoid a permanently fixed caption or clock position on the LCD.
    private static readonly (double X, double Y)[] PictureShifts =
        [(0, 0), (5, -4), (-5, 4), (4, 5), (-4, -5)];
    private static readonly (double X, double Y)[] ClockShifts =
        [(0, 0), (4, -3), (-4, 3), (3, 4), (-3, -4)];

    public static (BitmapSource Preview, byte[] Rgb565) RenderChooser(
        LcdAppletPage selected, byte brightness = 100)
    {
        if (!Enum.IsDefined(selected)) throw new ArgumentOutOfRangeException(nameof(selected));
        return Render(brightness, dc =>
        {
            dc.DrawRectangle(Brush(Background), null, new Rect(0, 0, Width, Height));
            dc.DrawRectangle(Brush(Color.FromRgb(30, 56, 81)), null, new Rect(0, 0, Width, 38));
            Text(dc, "LCD APPS", 14, 7, 19, Brushes.White, 280);

            DrawChoice(dc, LcdAppletPage.FunctionPage, selected, 48, "Function Keys");
            DrawChoice(dc, LcdAppletPage.PictureViewer, selected, 106, "Picture Viewer");
            DrawChoice(dc, LcdAppletPage.Clock, selected, 164, "Clock");
            Text(dc, "↑ / ↓ choose  ·  OK open  ·  Back close", 10, 223,
                11, Brush(Muted), 300);
        });
    }

    public static (BitmapSource Preview, byte[] Rgb565) RenderSettings(
        LcdSettingsItem selected, byte brightness = 100)
    {
        if (!Enum.IsDefined(selected)) throw new ArgumentOutOfRangeException(nameof(selected));
        return Render(brightness, dc =>
        {
            dc.DrawRectangle(Brush(Background), null, new Rect(0, 0, Width, Height));
            dc.DrawRectangle(Brush(Color.FromRgb(30, 56, 81)), null, new Rect(0, 0, Width, 38));
            Text(dc, "LCD SETTINGS", 14, 7, 19, Brushes.White, 280);

            var brightnessSelected = selected == LcdSettingsItem.Brightness;
            DrawSettingsRow(dc, 48, 68, brightnessSelected);
            DrawBrightnessGlyph(dc, 38, 80, Brush(Cyan));
            Text(dc, "Brightness", 75, 56, 19, Brushes.White, 175);
            Text(dc, $"{brightness}%", 249, 59, 16, Brush(Cyan), 51,
                TextAlignment.Right);
            dc.DrawRoundedRectangle(Brush(Color.FromRgb(47, 69, 84)), null,
                new Rect(77, 91, 218, 10), 5, 5);
            if (brightness > 0)
                dc.DrawRoundedRectangle(Brush(Color.FromRgb(35, 203, 184)), null,
                    new Rect(77, 91, 218 * brightness / 100d, 10), 5, 5);

            DrawSettingsRow(dc, 125, 63,
                selected == LcdSettingsItem.DesktopSettings);
            DrawDesktopSettingsGlyph(dc, 38, 157, Brush(Cyan));
            Text(dc, "Desktop settings", 75, 132, 18, Brushes.White, 215);
            Text(dc, "Pictures · clock · idle", 75, 158, 13,
                Brush(Muted), 215);

            Text(dc, "↑ / ↓ select  ·  ← / → adjust", 11, 202, 12,
                Brush(Muted), 298);
            Text(dc, "OK desktop  ·  Back close", 11, 220, 12,
                Brush(Muted), 298);
        });
    }

    /// <summary>
    /// Render a picture already decoded and frozen by the caller. Passing no
    /// image shows an empty-folder hint. Leave caption null during a slideshow
    /// so no static label remains over the user's pictures.
    /// </summary>
    public static (BitmapSource Preview, byte[] Rgb565) RenderPicture(
        BitmapSource? decodedImage, string? caption, bool paused, bool fill,
        int shiftIndex, byte brightness = 100)
    {
        var shift = PictureShifts[CycleIndex(shiftIndex, PictureShifts.Length)];
        return Render(brightness, dc =>
        {
            dc.DrawRectangle(Brush(Background), null, new Rect(0, 0, Width, Height));
            if (decodedImage is { PixelWidth: > 0, PixelHeight: > 0 })
            {
                var imageWidth = decodedImage.PixelWidth;
                var imageHeight = decodedImage.PixelHeight;
                // Fill overscans enough for each small position shift; Fit
                // preserves the full picture inside a dark matte.
                var scale = fill
                    ? Math.Max((Width + 16d) / imageWidth, (Height + 16d) / imageHeight)
                    : Math.Min((Width - 12d) / imageWidth, (Height - 12d) / imageHeight);
                var width = imageWidth * scale;
                var height = imageHeight * scale;
                dc.PushClip(new RectangleGeometry(new Rect(0, 0, Width, Height)));
                dc.DrawImage(decodedImage, new Rect(
                    (Width - width) / 2 + shift.X,
                    (Height - height) / 2 + shift.Y,
                    width, height));
                dc.Pop();
            }
            else
            {
                DrawPictureGlyph(dc, Width / 2d + shift.X, 83 + shift.Y, Brush(Cyan));
                Text(dc, string.IsNullOrWhiteSpace(caption)
                    ? "Choose a picture folder" : caption, 24 + shift.X,
                    140 + shift.Y, 18, Brushes.White, 272, TextAlignment.Center);
            }

            if (decodedImage is not null && !string.IsNullOrWhiteSpace(caption))
            {
                var left = 12 + shift.X;
                var top = 198 + shift.Y;
                dc.DrawRoundedRectangle(Brush(Color.FromArgb(210, 11, 21, 34)), null,
                    new Rect(left, top, 296, 30), 5, 5);
                Text(dc, caption, left + 8, top + 4, 15, Brushes.White, 280);
            }
            if (paused)
            {
                var left = 12 + shift.X;
                var top = 10 + shift.Y;
                dc.DrawRoundedRectangle(Brush(Color.FromArgb(210, 11, 21, 34)), null,
                    new Rect(left, top, 81, 28), 5, 5);
                Text(dc, "Paused", left + 8, top + 3, 15, Brushes.White, 66);
            }
        });
    }

    /// <summary>The caller passes current local time and advances shiftIndex.</summary>
    public static (BitmapSource Preview, byte[] Rgb565) RenderClock(
        DateTime localTime, bool use24Hour, bool showDate, int shiftIndex,
        byte brightness = 100)
    {
        var shift = ClockShifts[CycleIndex(shiftIndex, ClockShifts.Length)];
        var time = localTime.ToString(use24Hour ? "HH:mm" : "h:mm tt", CultureInfo.CurrentCulture);
        var date = localTime.ToString("ddd, MMM d", CultureInfo.CurrentCulture);
        return Render(brightness, dc =>
        {
            dc.DrawRectangle(Brush(Background), null, new Rect(0, 0, Width, Height));
            var centerX = Width / 2d + shift.X;
            var centerY = Height / 2d + shift.Y;
            dc.DrawEllipse(null, new Pen(Brush(Color.FromRgb(43, 91, 113)), 2),
                new Point(centerX, centerY + 3), 100, 100);
            Text(dc, time, centerX - 145, centerY - 39, use24Hour ? 55 : 45,
                Brushes.White, 290, TextAlignment.Center);
            if (showDate)
                Text(dc, date, centerX - 130, centerY + 28, 20,
                    Brush(Cyan), 260, TextAlignment.Center);
        });
    }

    /// <summary>
    /// Leave a subdued, original frame on the LCD after the desktop app exits.
    /// The mostly dark screen is distinct from an active function page while
    /// limiting the static bright area left on the display.
    /// </summary>
    public static (BitmapSource Preview, byte[] Rgb565) RenderStopped(
        byte brightness = 100) => Render(brightness, dc =>
    {
        dc.DrawRectangle(Brush(Color.FromRgb(3, 7, 12)), null,
            new Rect(0, 0, Width, Height));
        dc.PushOpacity(0.62);
        dc.DrawImage(StoppedBrandMark.Value, new Rect(119, 15, 82, 82));
        dc.Pop();
        dc.DrawLine(new Pen(Brush(Color.FromRgb(31, 69, 83)), 1),
            new Point(64, 151), new Point(256, 151));
        Text(dc, "OpenSPMouse", 24, 105, 27, Brush(Muted), 272,
            TextAlignment.Center);
        Text(dc, "Stopped", 60, 163, 18, Brush(Cyan), 200,
            TextAlignment.Center);
    });

    private static BitmapSource LoadBrandMark()
    {
        const string resourceName = "OpenSPMouse.App.Assets.openspmouse-mark.png";
        using var stream = typeof(LcdAppletRenderer).Assembly
            .GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded branding asset: {resourceName}");
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = 164;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static void DrawChoice(DrawingContext dc, LcdAppletPage page,
        LcdAppletPage selected, double top, string label)
    {
        var active = page == selected;
        var fill = active ? Color.FromRgb(24, 80, 83) : Panel;
        var edge = active ? Color.FromRgb(35, 203, 184) : Color.FromRgb(54, 80, 104);
        dc.DrawRoundedRectangle(Brush(fill), new Pen(Brush(edge), active ? 2 : 1),
            new Rect(9, top, 302, 50), 6, 6);
        switch (page)
        {
            case LcdAppletPage.FunctionPage:
                DrawFunctionGlyph(dc, 37, top + 25, Brush(Cyan));
                break;
            case LcdAppletPage.PictureViewer:
                DrawPictureGlyph(dc, 37, top + 25, Brush(Cyan));
                break;
            case LcdAppletPage.Clock:
                DrawClockGlyph(dc, 37, top + 25, Brush(Cyan));
                break;
        }
        Text(dc, label, 76, top + 10, 19, Brushes.White, 217);
        if (active)
            Text(dc, "›", 283, top + 8, 23, Brush(Cyan), 20);
    }

    private static void DrawSettingsRow(DrawingContext dc, double top,
        double height, bool active)
    {
        var fill = active ? Color.FromRgb(24, 80, 83) : Panel;
        var edge = active ? Color.FromRgb(35, 203, 184) : Color.FromRgb(54, 80, 104);
        dc.DrawRoundedRectangle(Brush(fill), new Pen(Brush(edge), active ? 2 : 1),
            new Rect(9, top, 302, height), 6, 6);
    }

    private static void DrawBrightnessGlyph(DrawingContext dc, double cx,
        double cy, Brush ink)
    {
        var pen = new Pen(ink, 2);
        dc.DrawEllipse(null, pen, new Point(cx, cy), 7, 7);
        for (var index = 0; index < 8; index++)
        {
            var angle = index * Math.PI / 4;
            var near = new Point(cx + Math.Cos(angle) * 11,
                cy + Math.Sin(angle) * 11);
            var far = new Point(cx + Math.Cos(angle) * 16,
                cy + Math.Sin(angle) * 16);
            dc.DrawLine(pen, near, far);
        }
    }

    private static void DrawDesktopSettingsGlyph(DrawingContext dc, double cx,
        double cy, Brush ink)
    {
        var pen = new Pen(ink, 2);
        dc.DrawRoundedRectangle(null, pen,
            new Rect(cx - 17, cy - 12, 34, 25), 2, 2);
        dc.DrawLine(pen, new Point(cx - 11, cy - 5), new Point(cx + 11, cy - 5));
        dc.DrawLine(pen, new Point(cx - 11, cy + 5), new Point(cx + 11, cy + 5));
        dc.DrawEllipse(ink, null, new Point(cx - 4, cy - 5), 3, 3);
        dc.DrawEllipse(ink, null, new Point(cx + 5, cy + 5), 3, 3);
    }

    private static void DrawFunctionGlyph(DrawingContext dc, double cx, double cy, Brush ink)
    {
        for (var row = 0; row < 2; row++)
        for (var column = 0; column < 3; column++)
            dc.DrawRoundedRectangle(ink, null,
                new Rect(cx - 16 + column * 11, cy - 10 + row * 12, 7, 7), 1, 1);
    }

    private static void DrawPictureGlyph(DrawingContext dc, double cx, double cy, Brush ink)
    {
        dc.DrawRoundedRectangle(null, new Pen(ink, 2),
            new Rect(cx - 18, cy - 13, 36, 27), 2, 2);
        dc.DrawEllipse(ink, null, new Point(cx + 8, cy - 6), 3, 3);
        var mountain = new StreamGeometry();
        using (var geometry = mountain.Open())
        {
            geometry.BeginFigure(new Point(cx - 14, cy + 9), false, false);
            geometry.PolyLineTo([
                new Point(cx - 4, cy - 2), new Point(cx + 3, cy + 5),
                new Point(cx + 8, cy), new Point(cx + 15, cy + 9)
            ], true, false);
        }
        mountain.Freeze();
        dc.DrawGeometry(null, new Pen(ink, 2), mountain);
    }

    private static void DrawClockGlyph(DrawingContext dc, double cx, double cy, Brush ink)
    {
        dc.DrawEllipse(null, new Pen(ink, 2), new Point(cx, cy), 14, 14);
        dc.DrawLine(new Pen(ink, 2), new Point(cx, cy), new Point(cx, cy - 8));
        dc.DrawLine(new Pen(ink, 2), new Point(cx, cy), new Point(cx + 7, cy + 4));
    }

    private static (BitmapSource Preview, byte[] Rgb565) Render(
        byte brightness, Action<DrawingContext> draw)
    {
        if (brightness > 100) throw new ArgumentOutOfRangeException(nameof(brightness));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) draw(dc);
        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();

        var bgra = new byte[Width * Height * 4];
        bitmap.CopyPixels(bgra, Width * 4, 0);
        var rgb565 = new byte[SpacePilotProDisplay.Rgb565Bytes];
        for (var i = 0; i < Width * Height; i++)
        {
            var pixel = i * 4;
            var blue = bgra[pixel];
            var green = bgra[pixel + 1];
            var red = bgra[pixel + 2];
            var packed = (ushort)(((red & 0xF8) << 8) |
                                  ((green & 0xFC) << 3) | (blue >> 3));
            rgb565[i * 2] = (byte)packed;
            rgb565[i * 2 + 1] = (byte)(packed >> 8);
        }

        var dimmed = LcdPixelDimming.Scale(rgb565, brightness);
        var preview = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgr565,
            null, dimmed, Width * 2);
        preview.Freeze();
        return (preview, dimmed);
    }

    private static int CycleIndex(int index, int count) => (index % count + count) % count;

    private static Brush Brush(Color color) => new SolidColorBrush(color);

    private static void Text(DrawingContext dc, string text, double x, double y,
        double size, Brush ink, double width, TextAlignment alignment = TextAlignment.Left)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, ink, 1)
        {
            MaxTextWidth = width,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = alignment
        };
        dc.DrawText(formatted, new Point(x, y));
    }
}
