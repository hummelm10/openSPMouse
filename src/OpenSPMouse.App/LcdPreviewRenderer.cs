using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenSPMouse.App.Hardware;
using OpenSPMouse.Core.Profiles;
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;
using Pen = System.Windows.Media.Pen;
using FlowDirection = System.Windows.FlowDirection;
using Point = System.Windows.Point;

namespace OpenSPMouse.App;

internal static class LcdPreviewRenderer
{
    public static (BitmapSource Preview, byte[] Rgb565) Render(ProfileDefinition profile,
        ProfileDefinition? globalFallback = null, byte brightness = 100, string? contextId = null)
    {
        const int width = 320, height = 240;
        var canvas = new DrawingVisual();
        using (var dc = canvas.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(11, 21, 34)), null, new Rect(0, 0, width, height));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(30, 56, 81)), null, new Rect(0, 0, width, 30));
            var context = profile.Contexts.FirstOrDefault(item =>
                string.Equals(item.Id, contextId, StringComparison.OrdinalIgnoreCase));
            var contextLabel = context?.Name;
            if (contextLabel is null && string.IsNullOrEmpty(contextId) &&
                string.Equals(profile.WebOrigin, OnshapeDefaults.Origin,
                    StringComparison.OrdinalIgnoreCase))
                contextLabel = "Part Studio";
            if (contextLabel is null && contextId == "fusion.sketch") contextLabel = "Sketch";
            if (contextLabel is null && (contextId == "fusion.design" ||
                contextId?.StartsWith("fusion.tab.", StringComparison.Ordinal) == true ||
                (string.IsNullOrEmpty(contextId) && profile.Executable?.Contains("fusion", StringComparison.OrdinalIgnoreCase) == true)))
                contextLabel = "Design";
            Text(dc, contextLabel is null ? profile.Name : profile.Name + " · " + contextLabel,
                11, 7, 15, Brushes.White, 205);
            DrawModeIndicators(dc, profile.Axes);
            for (var i = 0; i < 5; i++)
            {
                var key = i + 13;
                var binding = context?.Buttons.FirstOrDefault(b => b.Key == key) ??
                    profile.Buttons.FirstOrDefault(b => b.Key == key) ??
                    (profile.IsGlobal ? null : globalFallback?.Buttons.FirstOrDefault(b => b.Key == key));
                var top = 34 + i * 40;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(21, 39, 57)),
                    new Pen(new SolidColorBrush(Color.FromRgb(54, 80, 104)), 1),
                    new Rect(5, top, 310, 36), 4, 4);
                Text(dc, (i + 1).ToString(CultureInfo.InvariantCulture), 11, top + 8, 14,
                    new SolidColorBrush(Color.FromRgb(111, 205, 254)), 20);
                var x = 31;
                if (DrawIcon(dc, binding?.ShortIconPath, 32, top + 4, 28)) x = 68;
                Text(dc, Shorten(binding?.ShortLabel, "Unassigned"), x, top + 2, 13,
                    Brushes.White, 303 - x);
                // The smaller held pictogram and right-aligned caption share a
                // second line, leaving the primary action prominent above them.
                var hasLongIcon = DrawIcon(dc, binding?.LongIconPath, 289, top + 17, 18);
                Text(dc, "Hold: " + Shorten(binding?.LongLabel, "—"), x, top + 20, 11.5,
                    new SolidColorBrush(Color.FromRgb(178, 203, 222)),
                    (hasLongIcon ? 282 : 303) - x, TextAlignment.Right);
            }
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(canvas);
        bitmap.Freeze();
        var stride = width * 4;
        var bgra = new byte[stride * height];
        bitmap.CopyPixels(bgra, stride, 0);
        var rgb565 = new byte[width * height * 2];
        for (var i = 0; i < width * height; i++)
        {
            var b = bgra[i * 4];
            var g = bgra[i * 4 + 1];
            var r = bgra[i * 4 + 2];
            ushort packed = (ushort)(((r & 0xF8) << 8) | ((g & 0xFC) << 3) | (b >> 3));
            rgb565[i * 2] = (byte)packed;
            rgb565[i * 2 + 1] = (byte)(packed >> 8);
        }
        byte[] dimmed = LcdPixelDimming.Scale(rgb565, brightness);
        var preview = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr565,
            null, dimmed, width * 2);
        preview.Freeze();
        return (preview, dimmed);
    }

    private static void DrawModeIndicators(DrawingContext dc, AxisConfiguration axes)
    {
        // The same 320x240 header is sent to the device and shown in the GUI.
        // Three separated 26px cells make each hardware toggle readable on LCD.
        DrawModeIndicator(dc, 221, axes.DominantAxisOnly, ModeIndicator.Dominant);
        DrawModeIndicator(dc, 251, axes.TranslationEnabled, ModeIndicator.PanZoom);
        DrawModeIndicator(dc, 281, axes.RotationEnabled, ModeIndicator.Rotation);
    }

    private enum ModeIndicator { PanZoom, Rotation, Dominant }

    private static void DrawModeIndicator(DrawingContext dc, double x, bool enabled, ModeIndicator mode)
    {
        const double y = 3;
        var fill = new SolidColorBrush(enabled ? Color.FromRgb(24, 80, 83) : Color.FromRgb(43, 57, 69));
        var edge = new Pen(new SolidColorBrush(enabled ? Color.FromRgb(35, 203, 184) :
            Color.FromRgb(113, 133, 149)), 1);
        var ink = new Pen(new SolidColorBrush(enabled ? Color.FromRgb(225, 252, 248) :
            Color.FromRgb(151, 168, 181)), 1.8)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        dc.DrawRoundedRectangle(fill, edge, new Rect(x, y, 26, 24), 4, 4);

        var cx = x + 13;
        var cy = y + 12;
        switch (mode)
        {
            case ModeIndicator.PanZoom:
                // Four arrows represent cap translation, including zoom.
                dc.DrawLine(ink, new Point(cx - 7, cy), new Point(cx + 7, cy));
                dc.DrawLine(ink, new Point(cx, cy - 7), new Point(cx, cy + 7));
                dc.DrawLine(ink, new Point(cx - 7, cy), new Point(cx - 4, cy - 3));
                dc.DrawLine(ink, new Point(cx - 7, cy), new Point(cx - 4, cy + 3));
                dc.DrawLine(ink, new Point(cx + 7, cy), new Point(cx + 4, cy - 3));
                dc.DrawLine(ink, new Point(cx + 7, cy), new Point(cx + 4, cy + 3));
                dc.DrawLine(ink, new Point(cx, cy - 7), new Point(cx - 3, cy - 4));
                dc.DrawLine(ink, new Point(cx, cy - 7), new Point(cx + 3, cy - 4));
                dc.DrawLine(ink, new Point(cx, cy + 7), new Point(cx - 3, cy + 4));
                dc.DrawLine(ink, new Point(cx, cy + 7), new Point(cx + 3, cy + 4));
                break;
            case ModeIndicator.Rotation:
                dc.DrawEllipse(null, ink, new Point(cx, cy), 6, 6);
                // A small arrowhead separates rotation from dominant-axis mode.
                dc.DrawLine(ink, new Point(cx + 5, cy - 5), new Point(cx + 8, cy - 5));
                dc.DrawLine(ink, new Point(cx + 8, cy - 5), new Point(cx + 7, cy - 2));
                break;
            case ModeIndicator.Dominant:
                var subdued = new Pen(new SolidColorBrush(enabled ? Color.FromRgb(88, 151, 155) :
                    Color.FromRgb(128, 143, 153)), 1.4);
                dc.DrawLine(subdued, new Point(cx - 7, cy + 5), new Point(cx + 7, cy - 5));
                dc.DrawLine(subdued, new Point(cx - 7, cy - 5), new Point(cx + 7, cy + 5));
                dc.DrawLine(ink, new Point(cx, cy + 7), new Point(cx, cy - 7));
                dc.DrawLine(ink, new Point(cx, cy - 7), new Point(cx - 3, cy - 3));
                dc.DrawLine(ink, new Point(cx, cy - 7), new Point(cx + 3, cy - 3));
                break;
        }

        if (!enabled)
        {
            var slash = new Pen(new SolidColorBrush(Color.FromRgb(255, 176, 76)), 1.8);
            dc.DrawLine(slash, new Point(x + 5, y + 20), new Point(x + 21, y + 4));
        }
    }

    private static bool DrawIcon(DrawingContext dc, string? path, int x, int y, int size)
    {
        var resolved = ResolveIconPath(path);
        if (resolved is null || !File.Exists(resolved)) return false;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = size * 2;
            image.UriSource = new Uri(Path.GetFullPath(resolved));
            image.EndInit();
            image.Freeze();
            dc.DrawImage(image, new Rect(x, y, size, size));
            return true;
        }
        catch { return false; }
    }

    internal static string? ResolveIconPath(string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured)) return null;
        const string prefix = "builtin:";
        if (!configured.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return configured;
        var name = configured[prefix.Length..];
        if (name.Length is 0 or > 64 || name.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch == '-')))
            return null;
        return Path.Combine(AppContext.BaseDirectory, "Assets", "ButtonIcons", name + ".png");
    }

    private static string Shorten(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Length > 35 ? value[..32] + "…" : value;

    private static void Text(DrawingContext dc, string text, double x, double y, double size,
        System.Windows.Media.Brush brush, double maxWidth, TextAlignment alignment = TextAlignment.Left)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), size, brush, 1)
        {
            MaxTextWidth = maxWidth,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = alignment
        };
        dc.DrawText(formatted, new Point(x, y));
    }
}
