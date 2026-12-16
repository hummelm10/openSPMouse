using System.Drawing;
using System.Drawing.Imaging;
using OpenSPMouse.App;

namespace OpenSPMouse.Tests;

public sealed class PictureLibraryTests
{
    [Fact]
    public async Task ScanUsesSupportedFilesInFilenameOrder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "openspmouse-pictures-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "b.jpg"), "test");
            File.WriteAllText(Path.Combine(folder, "A.PNG"), "test");
            File.WriteAllText(Path.Combine(folder, "notes.txt"), "test");
            var result = await PictureLibrary.ScanAsync(folder);
            Assert.Null(result.Error);
            Assert.False(result.Truncated);
            Assert.Equal(["A.PNG", "b.jpg"], result.Files.Select(Path.GetFileName));
        }
        finally
        {
            foreach (var file in Directory.EnumerateFiles(folder)) File.Delete(file);
            Directory.Delete(folder);
        }
    }

    [Theory]
    [InlineData(640, 480)]
    [InlineData(160, 480)]
    public async Task DecodeReturnsSmallFrozenImageAndReleasesFile(int width, int height)
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-picture-" +
            Guid.NewGuid().ToString("N") + ".png");
        try
        {
            using (var bitmap = new Bitmap(width, height))
            {
                using var graphics = Graphics.FromImage(bitmap);
                graphics.Clear(Color.DarkBlue);
                bitmap.Save(path, ImageFormat.Png);
            }
            var image = await PictureLibrary.LoadAsync(path);
            Assert.NotNull(image);
            Assert.True(image.IsFrozen);
            Assert.InRange(image.PixelWidth, 1, 320);
            Assert.InRange(image.PixelHeight, 1, 240);
            File.Delete(path);
            Assert.False(File.Exists(path));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
