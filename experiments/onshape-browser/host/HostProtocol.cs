using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace OpenSPMouse.OnshapeBrowserHost;

public readonly record struct BrowserSnapshot(bool Active, string? Origin,
    int BrowserWindowId, string? Page = null, bool KeyboardReady = false);

public readonly record struct BrowserTargetReport(
    [property: JsonPropertyName("version")] int Version,
    [property: JsonPropertyName("active")] bool Active,
    [property: JsonPropertyName("origin")] string? Origin,
    [property: JsonPropertyName("foregroundWindow")] long ForegroundWindow,
    [property: JsonPropertyName("browserWindowId")] int BrowserWindowId,
    [property: JsonPropertyName("browser")] string Browser,
    [property: JsonPropertyName("page")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Page = null,
    [property: JsonPropertyName("keyboardReady")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool KeyboardReady = false);

/// <summary>
/// Clear a previous browser window before changing target. The extension's
/// window ID is advisory; the desktop also checks the sampled Windows HWND.
/// </summary>
public sealed class BrowserReportTracker
{
    private BrowserTargetReport? _last;

    public IReadOnlyList<BrowserTargetReport> Apply(BrowserSnapshot snapshot,
        long foregroundWindow, string? browser)
    {
        var reports = new List<BrowserTargetReport>(2);
        var active = snapshot.Active && foregroundWindow > 0 &&
            snapshot.BrowserWindowId > 0 &&
            browser is "chrome.exe" or "msedge.exe";
        if (_last is { } previous && (!active ||
            previous.ForegroundWindow != foregroundWindow ||
            previous.BrowserWindowId != snapshot.BrowserWindowId ||
            previous.Page != snapshot.Page ||
            !string.Equals(previous.Browser, browser,
                StringComparison.OrdinalIgnoreCase)))
        {
            reports.Add(previous with { Active = false, Origin = null, Page = null,
                KeyboardReady = false });
            _last = null;
        }
        if (active)
        {
            var report = new BrowserTargetReport(2, true, snapshot.Origin,
                foregroundWindow, snapshot.BrowserWindowId, browser!, snapshot.Page,
                snapshot.KeyboardReady);
            reports.Add(report);
            _last = report;
        }
        return reports;
    }
}

/// <summary>Pure validation for the experimental browser identity channel.</summary>
public static class HostProtocol
{
    public const string OnshapeOrigin = "https://cad.onshape.com";
    public const string PipeName = "OpenSPMouse.BrowserTarget.v2";
    public const int MaxMessageBytes = 4096;

    public static bool IsValidPage(string? page) =>
        page is "part-studio" or "assembly" or "drawing";

    public static bool TryNormalizeExtensionOrigin(string? value, out string normalized)
    {
        normalized = string.Empty;
        if (value is null || !Regex.IsMatch(value,
                @"\Achrome-extension://[a-p]{32}/?\z", RegexOptions.CultureInvariant))
            return false;
        normalized = value.TrimEnd('/') + "/";
        return true;
    }

    public static bool IsAllowedCaller(string? caller, IEnumerable<string> allowed)
    {
        if (!TryNormalizeExtensionOrigin(caller, out var normalized)) return false;
        return allowed.Any(item =>
            TryNormalizeExtensionOrigin(item, out var candidate) &&
            string.Equals(normalized, candidate, StringComparison.Ordinal));
    }

    public static bool TryParseSnapshot(ReadOnlyMemory<byte> json, out BrowserSnapshot snapshot)
    {
        snapshot = default;
        if (json.Length is 0 or > MaxMessageBytes) return false;
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 4 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                root.EnumerateObject().Any(property => property.Name is not
                    ("version" or "active" or "origin" or "browserWindowId" or
                     "page" or "keyboardReady")) ||
                !root.TryGetProperty("version", out var version) ||
                version.ValueKind != JsonValueKind.Number ||
                !version.TryGetInt32(out var number) || number != 2 ||
                !root.TryGetProperty("active", out var active) ||
                active.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                !root.TryGetProperty("browserWindowId", out var browserWindow) ||
                browserWindow.ValueKind != JsonValueKind.Number ||
                !browserWindow.TryGetInt32(out var browserWindowId) ||
                browserWindowId < 0)
                return false;
            if (active.ValueKind == JsonValueKind.False)
            {
                if (root.TryGetProperty("page", out _) ||
                    root.TryGetProperty("keyboardReady", out _)) return false;
                snapshot = new BrowserSnapshot(false, null, browserWindowId);
                return true;
            }
            if (browserWindowId == 0 ||
                !root.TryGetProperty("origin", out var origin) ||
                origin.ValueKind != JsonValueKind.String ||
                !IsExactOnshapeOrigin(origin.GetString()))
                return false;
            string? page = null;
            if (root.TryGetProperty("page", out var pageValue))
            {
                if (pageValue.ValueKind != JsonValueKind.String ||
                    !IsValidPage(pageValue.GetString())) return false;
                page = pageValue.GetString();
            }
            var keyboardReady = false;
            if (root.TryGetProperty("keyboardReady", out var readyValue))
            {
                if (readyValue.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    return false;
                keyboardReady = readyValue.GetBoolean();
                if (keyboardReady && page is not ("part-studio" or "assembly")) return false;
            }
            snapshot = new BrowserSnapshot(true, OnshapeOrigin, browserWindowId,
                page, keyboardReady);
            return true;
        }
        catch (JsonException) { return false; }
        catch (FormatException) { return false; }
    }

    public static bool IsExactOnshapeOrigin(string? origin) =>
        string.Equals(origin, OnshapeOrigin, StringComparison.Ordinal);
}
