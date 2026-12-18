using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenSPMouse.App;
using OpenSPMouse.App.Hardware;
using OpenSPMouse.Core.Display;

namespace OpenSPMouse.Tests.Display;

public sealed class LcdAppletRendererTests
{
    [Fact]
    public void ChooserProducesDistinctFrozenFramesAtLcdResolution()
    {
        RunOnSta(() =>
        {
            var keys = LcdAppletRenderer.RenderChooser(LcdAppletPage.FunctionPage);
            var pictures = LcdAppletRenderer.RenderChooser(LcdAppletPage.PictureViewer);
            var blank = LcdAppletRenderer.RenderChooser(LcdAppletPage.Clock, 0);

            Assert.Equal(SpacePilotProDisplay.Width, keys.Preview.PixelWidth);
            Assert.Equal(SpacePilotProDisplay.Height, keys.Preview.PixelHeight);
            Assert.True(keys.Preview.IsFrozen);
            Assert.Equal(SpacePilotProDisplay.Rgb565Bytes, keys.Rgb565.Length);
            Assert.NotEqual(keys.Rgb565, pictures.Rgb565);
            Assert.All(blank.Rgb565, value => Assert.Equal((byte)0, value));
        });
    }

    [Fact]
    public void PictureAndClockContentMovesWhenShiftIndexAdvances()
    {
        RunOnSta(() =>
        {
            var imagePixels = Enumerable.Repeat((byte)255, 16 * 16 * 4).ToArray();
            var image = BitmapSource.Create(16, 16, 96, 96, PixelFormats.Bgra32,
                null, imagePixels, 16 * 4);
            image.Freeze();

            var pictureA = LcdAppletRenderer.RenderPicture(image, null, false,
                fill: false, shiftIndex: 0);
            var pictureB = LcdAppletRenderer.RenderPicture(image, null, false,
                fill: false, shiftIndex: 1);
            Assert.NotEqual(pictureA.Rgb565, pictureB.Rgb565);

            var time = new DateTime(2026, 12, 15, 18, 35, 0);
            var clockA = LcdAppletRenderer.RenderClock(time, true, true, 0);
            var clockB = LcdAppletRenderer.RenderClock(time, true, true, 1);
            Assert.NotEqual(clockA.Rgb565, clockB.Rgb565);
            Assert.Equal(SpacePilotProDisplay.Rgb565Bytes, clockA.Rgb565.Length);
        });
    }

    [Fact]
    public void ClockKeepsItsContentInsideTheDisplayAcrossEveryShift()
    {
        RunOnSta(() =>
        {
            const int safeMargin = 10;
            const int red = 11, green = 21, blue = 34;
            var background = (ushort)(((red & 0xF8) << 8) |
                                      ((green & 0xFC) << 3) | (blue >> 3));
            var time = new DateTime(2026, 12, 28, 23, 59, 0);

            foreach (var use24Hour in new[] { false, true })
            foreach (var showDate in new[] { false, true })
            for (var shift = 0; shift < 5; shift++)
            {
                var frame = LcdAppletRenderer.RenderClock(time, use24Hour,
                    showDate, shift).Rgb565;
                for (var y = 0; y < SpacePilotProDisplay.Height; y++)
                for (var x = 0; x < SpacePilotProDisplay.Width; x++)
                {
                    if (x >= safeMargin &&
                        x < SpacePilotProDisplay.Width - safeMargin &&
                        y >= safeMargin &&
                        y < SpacePilotProDisplay.Height - safeMargin)
                        continue;
                    var offset = (y * SpacePilotProDisplay.Width + x) * 2;
                    var actual = (ushort)(frame[offset] | frame[offset + 1] << 8);
                    Assert.Equal(background, actual);
                }
            }
        });
    }

    [Fact]
    public void SettingsShowsSelectionAndUsesTheSavedImageBrightness()
    {
        RunOnSta(() =>
        {
            var brightness = LcdAppletRenderer.RenderSettings(
                LcdSettingsItem.Brightness, 70);
            var desktop = LcdAppletRenderer.RenderSettings(
                LcdSettingsItem.DesktopSettings, 70);
            var blank = LcdAppletRenderer.RenderSettings(
                LcdSettingsItem.Brightness, 0);

            Assert.Equal(SpacePilotProDisplay.Rgb565Bytes, brightness.Rgb565.Length);
            Assert.Equal(SpacePilotProDisplay.Width, brightness.Preview.PixelWidth);
            Assert.Equal(SpacePilotProDisplay.Height, brightness.Preview.PixelHeight);
            Assert.NotEqual(brightness.Rgb565, desktop.Rgb565);
            Assert.All(blank.Rgb565, value => Assert.Equal((byte)0, value));
        });
    }

    [Fact]
    public void StoppedFrameIsDarkDistinctAndRespectsImageBrightness()
    {
        RunOnSta(() =>
        {
            var stopped = LcdAppletRenderer.RenderStopped();
            var chooser = LcdAppletRenderer.RenderChooser(LcdAppletPage.FunctionPage);
            var blank = LcdAppletRenderer.RenderStopped(0);

            Assert.Equal(SpacePilotProDisplay.Width, stopped.Preview.PixelWidth);
            Assert.Equal(SpacePilotProDisplay.Height, stopped.Preview.PixelHeight);
            Assert.True(stopped.Preview.IsFrozen);
            Assert.Equal(SpacePilotProDisplay.Rgb565Bytes, stopped.Rgb565.Length);
            Assert.NotEqual(chooser.Rgb565, stopped.Rgb565);
            Assert.All(blank.Rgb565, value => Assert.Equal((byte)0, value));

            // A small amount of text may be bright, but the final image is
            // mostly subdued so it does not leave a full bright LCD page.
            var brightPixels = 0;
            for (var offset = 0; offset < stopped.Rgb565.Length; offset += 2)
            {
                var pixel = stopped.Rgb565[offset] | (stopped.Rgb565[offset + 1] << 8);
                var red = ((pixel >> 11) & 0x1f) * 255 / 31;
                var green = ((pixel >> 5) & 0x3f) * 255 / 63;
                var blue = (pixel & 0x1f) * 255 / 31;
                if (Math.Max(red, Math.Max(green, blue)) >= 120) brightPixels++;
            }
            Assert.InRange(brightPixels, 100, SpacePilotProDisplay.Width * SpacePilotProDisplay.Height / 6);
        });
    }

    [Fact]
    public void StoppedFrameKeepsBrandMarkAndStatusInsideTheDisplay()
    {
        RunOnSta(() =>
        {
            var frame = LcdAppletRenderer.RenderStopped().Rgb565;
            var amberMarkPixels = 0;
            var tealMarkPixels = 0;
            var cyanStatusPixels = 0;

            for (var y = 0; y < SpacePilotProDisplay.Height; y++)
            for (var x = 0; x < SpacePilotProDisplay.Width; x++)
            {
                var offset = (y * SpacePilotProDisplay.Width + x) * 2;
                var pixel = frame[offset] | frame[offset + 1] << 8;
                var red = ((pixel >> 11) & 0x1f) * 255 / 31;
                var green = ((pixel >> 5) & 0x3f) * 255 / 63;
                var blue = (pixel & 0x1f) * 255 / 31;

                if (x is >= 112 and <= 208 && y is >= 15 and <= 97)
                {
                    if (red > green + 30 && green > blue + 25 && red > 80)
                        amberMarkPixels++;
                    if (green > red + 30 && green > blue + 20 && green > 50)
                        tealMarkPixels++;
                }
                if (x is >= 90 and <= 230 && y is >= 160 and <= 197 &&
                    blue > red + 25 && green > red + 15)
                    cyanStatusPixels++;

                // The exit message stays away from the LCD's outer edge.
                if (x < 8 || x >= SpacePilotProDisplay.Width - 8 ||
                    y < 8 || y >= SpacePilotProDisplay.Height - 8)
                    Assert.InRange(Math.Max(red, Math.Max(green, blue)), 0, 16);
            }

            Assert.True(amberMarkPixels > 30, "The project mark lost its amber orbit");
            Assert.True(tealMarkPixels > 30, "The project mark lost its teal orbit");
            Assert.True(cyanStatusPixels > 30, "The Stopped status is missing");
        });
    }

    [Fact]
    public void OptionalAppletFramesCanBeExportedForVisualInspection()
    {
        var directory = Environment.GetEnvironmentVariable("OPENSPMOUSE_LCD_APPLET_PREVIEW_DIR");
        if (string.IsNullOrWhiteSpace(directory)) return;
        RunOnSta(() =>
        {
            Directory.CreateDirectory(directory);
            var pixels = new byte[96 * 64 * 4];
            for (var y = 0; y < 64; y++)
            for (var x = 0; x < 96; x++)
            {
                var index = (y * 96 + x) * 4;
                pixels[index] = (byte)(80 + x);
                pixels[index + 1] = (byte)(45 + y * 2);
                pixels[index + 2] = (byte)(16 + x * 2);
                pixels[index + 3] = 255;
            }
            var picture = BitmapSource.Create(96, 64, 96, 96,
                PixelFormats.Bgra32, null, pixels, 96 * 4);
            picture.Freeze();
            Save("chooser.png", LcdAppletRenderer.RenderChooser(LcdAppletPage.PictureViewer).Preview);
            Save("settings.png", LcdAppletRenderer.RenderSettings(
                LcdSettingsItem.Brightness, 100).Preview);
            Save("picture.png", LcdAppletRenderer.RenderPicture(picture, null, false,
                fill: true, shiftIndex: 1).Preview);
            Save("clock.png", LcdAppletRenderer.RenderClock(
                new DateTime(2026, 12, 15, 18, 35, 0), false, true, 0).Preview);
            Save("stopped.png", LcdAppletRenderer.RenderStopped().Preview);

            void Save(string name, BitmapSource frame)
            {
                using var stream = File.Create(Path.Combine(directory, name));
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(frame));
                encoder.Save(stream);
            }
        });
    }

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "LCD applet rendering stalled");
        if (failure is not null) throw failure;
    }
}
