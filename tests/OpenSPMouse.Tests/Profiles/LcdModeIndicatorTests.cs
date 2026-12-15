using System.Windows.Media.Imaging;
using OpenSPMouse.App;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class LcdModeIndicatorTests
{
    [Fact]
    public void ThreePhysicalModeButtonsHaveGlobalToggleActions()
    {
        var document = new ProfileDocument();
        var global = document.GlobalProfile;

        Assert.Equal(ButtonActionKind.ToggleRotation, document.ResolveButton(global, 27)?.ShortAction.Kind);
        Assert.Equal(ButtonActionKind.ToggleTranslation, document.ResolveButton(global, 28)?.ShortAction.Kind);
        Assert.Equal(ButtonActionKind.ToggleDominant, document.ResolveButton(global, 29)?.ShortAction.Kind);

        var fusion = document.ForExecutable("Fusion360.exe");
        Assert.Equal(ButtonActionKind.ToggleRotation, document.ResolveButton(fusion, 27)?.ShortAction.Kind);
        Assert.Equal(ButtonActionKind.ToggleTranslation, document.ResolveButton(fusion, 28)?.ShortAction.Kind);
        Assert.Equal(ButtonActionKind.ToggleDominant, document.ResolveButton(fusion, 29)?.ShortAction.Kind);
    }

    [Fact]
    public void EachModeChangesOnlyItsOwnHeaderIndicator()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var document = new ProfileDocument();
                var global = document.GlobalProfile;
                global.Axes.TranslationEnabled = true;
                global.Axes.RotationEnabled = true;
                global.Axes.DominantAxisOnly = false;
                var baseline = Render(global);

                global.Axes.TranslationEnabled = false;
                var noPanZoom = Render(global);
                Assert.Equal(Cell(baseline, 221), Cell(noPanZoom, 221));
                AssertDifferent(Cell(baseline, 251), Cell(noPanZoom, 251));
                Assert.Equal(Cell(baseline, 281), Cell(noPanZoom, 281));
                global.Axes.TranslationEnabled = true;

                global.Axes.RotationEnabled = false;
                var noRotation = Render(global);
                Assert.Equal(Cell(baseline, 221), Cell(noRotation, 221));
                Assert.Equal(Cell(baseline, 251), Cell(noRotation, 251));
                AssertDifferent(Cell(baseline, 281), Cell(noRotation, 281));
                global.Axes.RotationEnabled = true;

                global.Axes.DominantAxisOnly = true;
                var dominant = Render(global);
                AssertDifferent(Cell(baseline, 221), Cell(dominant, 221));
                Assert.Equal(Cell(baseline, 251), Cell(dominant, 251));
                Assert.Equal(Cell(baseline, 281), Cell(dominant, 281));
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "LCD rendering stalled");
        if (failure is not null) throw failure;
    }

    [Fact]
    public void OptionalLocalFrameCanBeExportedForVisualInspection()
    {
        var destination = Environment.GetEnvironmentVariable("OPENSPMOUSE_LCD_PREVIEW_PATH");
        if (string.IsNullOrWhiteSpace(destination)) return;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var document = new ProfileDocument();
                var global = document.GlobalProfile;
                var allOff = Environment.GetEnvironmentVariable("OPENSPMOUSE_LCD_PREVIEW_ALL_OFF") == "1";
                global.Axes.TranslationEnabled = !allOff;
                global.Axes.RotationEnabled = !allOff;
                global.Axes.DominantAxisOnly = !allOff;
                var frame = LcdPreviewRenderer.Render(global, null, 100);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using var stream = File.Create(destination);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(frame.Preview));
                encoder.Save(stream);
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "LCD export stalled");
        if (failure is not null) throw failure;
    }

    private static byte[] Render(ProfileDefinition profile) => LcdPreviewRenderer.Render(profile, null, 100).Rgb565;

    private static byte[] Cell(byte[] rgb565, int left)
    {
        var pixels = new byte[26 * 24 * 2];
        for (var y = 3; y < 27; y++)
            Array.Copy(rgb565, (y * 320 + left) * 2, pixels, (y - 3) * 26 * 2, 26 * 2);
        return pixels;
    }

    private static void AssertDifferent(byte[] left, byte[] right) =>
        Assert.False(left.SequenceEqual(right));
}
