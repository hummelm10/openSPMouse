using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace OpenSPMouse.App.Updates;

internal sealed record ReleaseUpdate(string Tag, SemanticVersion Version, Uri ReleasePage);

/// <summary>Checks only the public core repository; no GitHub credentials are used.</summary>
internal sealed class GitHubReleaseUpdateChecker(HttpClient httpClient)
{
    internal static readonly Uri LatestReleaseEndpoint =
        new("https://api.github.com/repos/hummelm10/openSPMouse/releases/latest");

    internal async Task<ReleaseUpdate?> CheckAsync(SemanticVersion installed,
        CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseEndpoint);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("OpenSPMouse", installed.ToString()));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var response = await httpClient.SendAsync(request,
                HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            // An anonymous 404 is expected while the core repository has no
            // public release (or remains private). Other failures are quiet too.
            if (response.StatusCode != HttpStatusCode.OK) return null;

            await using var body = await response.Content.ReadAsStreamAsync(deadline.Token)
                .ConfigureAwait(false);
            using var json = await JsonDocument.ParseAsync(body,
                cancellationToken: deadline.Token).ConfigureAwait(false);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("tag_name", out var tagProperty) ||
                tagProperty.ValueKind != JsonValueKind.String ||
                !root.TryGetProperty("html_url", out var urlProperty) ||
                urlProperty.ValueKind != JsonValueKind.String) return null;

            var tag = tagProperty.GetString();
            if (!SemanticVersion.TryParse(tag, out var latest) || latest.CompareTo(installed) <= 0 ||
                !TryReleasePage(urlProperty.GetString(), tag!, out var page)) return null;
            return new ReleaseUpdate(tag!, latest, page);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or
                                   OperationCanceledException or ObjectDisposedException)
        {
            return null;
        }
    }

    private static bool TryReleasePage(string? text, string tag, out Uri page)
    {
        page = null!;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var candidate) ||
            candidate.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(candidate.Host, "github.com", StringComparison.OrdinalIgnoreCase) ||
            !candidate.IsDefaultPort || candidate.UserInfo.Length != 0) return false;
        const string prefix = "/hummelm10/openSPMouse/releases/tag/";
        if (!candidate.AbsolutePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(Uri.UnescapeDataString(candidate.AbsolutePath[prefix.Length..]), tag,
                StringComparison.Ordinal)) return false;
        page = candidate;
        return true;
    }
}
