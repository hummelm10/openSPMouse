using System.IO;
using System.Windows.Media.Imaging;

namespace OpenSPMouse.App;

internal sealed record PictureScanResult(IReadOnlyList<string> Files, string? Error, bool Truncated);

/// <summary>
/// Lists user-selected pictures and decodes one small, frozen image at a time.
/// File discovery and WIC decoding stay off the WPF dispatcher thread.
/// </summary>
internal static class PictureLibrary
{
    private const int MaxFiles = 5_000;
    private const int TargetWidth = 320;
    private const int TargetHeight = 240;
    private static readonly SemaphoreSlim DecodeGate = new(1, 1);
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif"
    };

    public static Task<PictureScanResult> ScanAsync(string? folder,
        CancellationToken cancellationToken = default) => Task.Run(() =>
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(folder))
            return new PictureScanResult([], "Choose a picture folder.", false);

        try
        {
            var fullPath = Path.GetFullPath(folder);
            if (!Directory.Exists(fullPath))
                return new PictureScanResult([], "Picture folder is unavailable.", false);

            var files = new List<string>();
            var truncated = false;
            foreach (var path in Directory.EnumerateFiles(fullPath))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!Extensions.Contains(Path.GetExtension(path))) continue;
                if (files.Count == MaxFiles)
                {
                    truncated = true;
                    break;
                }
                files.Add(path);
            }
            files.Sort((left, right) =>
            {
                var names = StringComparer.OrdinalIgnoreCase.Compare(
                    Path.GetFileName(left), Path.GetFileName(right));
                return names != 0 ? names : StringComparer.Ordinal.Compare(left, right);
            });
            return new PictureScanResult(files.ToArray(), null, truncated);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            return new PictureScanResult([], "Picture folder cannot be read.", false);
        }
    }, cancellationToken);

    /// <summary>
    /// Returns an aspect-preserving BitmapSource bounded by 320x240 pixels.
    /// The image is fully loaded and frozen before either file stream closes,
    /// so callers may display it on the UI thread without locking the file.
    /// </summary>
    public static async Task<BitmapSource?> LoadAsync(string path,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !Extensions.Contains(Path.GetExtension(path)))
            return null;

        await DecodeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await DecodeOnStaThreadAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or InvalidOperationException
            or System.Runtime.InteropServices.COMException or OutOfMemoryException)
        {
            return null;
        }
        finally { DecodeGate.Release(); }
    }

    private static Task<BitmapSource?> DecodeOnStaThreadAsync(string path,
        CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<BitmapSource?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var metadataStream = OpenShared(path);
                var decoder = BitmapDecoder.Create(metadataStream,
                    BitmapCreateOptions.DelayCreation, BitmapCacheOption.OnDemand);
                if (decoder.Frames.Count == 0) { completion.TrySetResult(null); return; }
                var width = decoder.Frames[0].PixelWidth;
                var height = decoder.Frames[0].PixelHeight;
                if (width <= 0 || height <= 0) { completion.TrySetResult(null); return; }

                cancellationToken.ThrowIfCancellationRequested();
                using var imageStream = OpenShared(path);
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = imageStream;
                if ((long)width * TargetHeight >= (long)height * TargetWidth)
                    image.DecodePixelWidth = TargetWidth;
                else
                    image.DecodePixelHeight = TargetHeight;
                image.EndInit();
                image.Freeze();
                cancellationToken.ThrowIfCancellationRequested();
                completion.TrySetResult(image);
            }
            catch (OperationCanceledException)
            {
                completion.TrySetCanceled(cancellationToken);
            }
            catch (Exception ex)
            {
                completion.TrySetException(ex);
            }
        }) { IsBackground = true, Name = "OpenSPMouse picture decoder" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static FileStream OpenShared(string path) => new(path, FileMode.Open,
        FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
}
