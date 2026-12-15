using System.Windows.Media.Imaging;
using OpenSPMouse.App;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class LcdTileLayoutTests
{
    [Fact]
    public void HeldCaptionsAreLegibleAtTheLowerRightOfAllFiveTiles()
    {
        RunOnSta(() =>
        {
            var global = new ProfileDocument().GlobalProfile;
            foreach (var key in Enumerable.Range(13, 5))
            {
                var binding = global.Buttons.Single(button => button.Key == key);
                binding.LongLabel = "X";
                binding.LongIconPath = null;
            }

            var pixels = LcdPreviewRenderer.Render(global).Rgb565;
            for (var row = 0; row < 5; row++)
            {
                var top = 34 + row * 40;
                Assert.True(HasLightInk(pixels, 240, 304, top + 22, top + 34),
                    $"Held caption is missing from tile {row + 1}'s lower right");
                Assert.False(HasLightInk(pixels, 68, 190, top + 22, top + 34),
                    $"Held caption intrudes into tile {row + 1}'s primary-action area");
            }
        });
    }

    [Fact]
    public void HeldIconsAndCaptionsStayInsideTheirOwnTile()
    {
        RunOnSta(() =>
        {
            var global = new ProfileDocument().GlobalProfile;
            foreach (var key in Enumerable.Range(13, 5))
            {
                var binding = global.Buttons.Single(button => button.Key == key);
                binding.LongLabel = "X";
                binding.LongIconPath = null;
            }

            for (var row = 0; row < 5; row++)
            {
                var binding = global.Buttons.Single(button => button.Key == row + 13);
                var withoutIcon = LcdPreviewRenderer.Render(global).Rgb565;
                binding.LongIconPath = "builtin:generic-copy";
                var withIcon = LcdPreviewRenderer.Render(global).Rgb565;
                binding.LongIconPath = null;

                var changed = 0;
                var top = 34 + row * 40;
                for (var y = 0; y < 240; y++)
                for (var x = 0; x < 320; x++)
                {
                    var offset = (y * 320 + x) * 2;
                    if (withoutIcon[offset] == withIcon[offset] &&
                        withoutIcon[offset + 1] == withIcon[offset + 1]) continue;
                    changed++;
                    Assert.True(x >= 68 && x <= 307 && y >= top + 17 && y <= top + 35,
                        $"Tile {row + 1} changed outside its held-action area at ({x}, {y})");
                }
                Assert.True(changed > 30, $"Held icon is missing from tile {row + 1}");
            }
        });
    }

    [Fact]
    public void OptionalFusionSolidFrameCanBeExportedForVisualInspection()
    {
        var destination = Environment.GetEnvironmentVariable("OPENSPMOUSE_LCD_TILE_PREVIEW_PATH");
        if (string.IsNullOrWhiteSpace(destination)) return;
        RunOnSta(() =>
        {
            var document = new ProfileDocument();
            var fusion = document.ForExecutable("Fusion360.exe");
            var frame = LcdPreviewRenderer.Render(fusion, document.GlobalProfile, 100,
                "fusion.tab.solidtab");
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            using var stream = File.Create(destination);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(frame.Preview));
            encoder.Save(stream);
        });
    }

    private static bool HasLightInk(byte[] pixels, int left, int right, int top, int bottom)
    {
        for (var y = top; y < bottom; y++)
        for (var x = left; x < right; x++)
        {
            var offset = (y * 320 + x) * 2;
            var value = (ushort)(pixels[offset] | pixels[offset + 1] << 8);
            if ((value >> 11) * 255 / 31 > 120) return true;
        }
        return false;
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
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "LCD rendering stalled");
        if (failure is not null) throw failure;
    }
}
