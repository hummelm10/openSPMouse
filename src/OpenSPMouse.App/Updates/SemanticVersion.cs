using System.Globalization;

namespace OpenSPMouse.App.Updates;

/// <summary>SemVer precedence for release tags and the installed build.</summary>
internal readonly struct SemanticVersion : IComparable<SemanticVersion>
{
    private readonly string[]? _preRelease;

    private SemanticVersion(int major, int minor, int patch, string[]? preRelease)
    {
        Major = major;
        Minor = minor;
        Patch = patch;
        _preRelease = preRelease;
    }

    internal int Major { get; }
    internal int Minor { get; }
    internal int Patch { get; }

    internal static bool TryParse(string? text, out SemanticVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 128) return false;
        var value = text.Trim();
        if (value.StartsWith('v') || value.StartsWith('V')) value = value[1..];

        var buildIndex = value.IndexOf('+');
        if (buildIndex >= 0)
        {
            if (!ValidIdentifiers(value[(buildIndex + 1)..], allowNumericLeadingZeros: true)) return false;
            value = value[..buildIndex];
        }

        string[]? preRelease = null;
        var preIndex = value.IndexOf('-');
        if (preIndex >= 0)
        {
            var suffix = value[(preIndex + 1)..];
            if (!ValidIdentifiers(suffix, allowNumericLeadingZeros: false)) return false;
            preRelease = suffix.Split('.');
            value = value[..preIndex];
        }

        var numbers = value.Split('.');
        if (numbers.Length != 3 ||
            !TryNumber(numbers[0], out var major) ||
            !TryNumber(numbers[1], out var minor) ||
            !TryNumber(numbers[2], out var patch)) return false;
        version = new SemanticVersion(major, minor, patch, preRelease);
        return true;
    }

    private static bool TryNumber(string text, out int number)
    {
        number = 0;
        return text.Length > 0 && (text.Length == 1 || text[0] != '0') &&
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    private static bool ValidIdentifiers(string value, bool allowNumericLeadingZeros) =>
        value.Length > 0 && value.Split('.').All(part => part.Length > 0 &&
            part.All(character => character is >= '0' and <= '9' or >= 'A' and <= 'Z' or
                >= 'a' and <= 'z' or '-') &&
            (allowNumericLeadingZeros || !part.All(char.IsDigit) ||
             part.Length == 1 || part[0] != '0'));

    public int CompareTo(SemanticVersion other)
    {
        var order = Major.CompareTo(other.Major);
        if (order != 0) return order;
        order = Minor.CompareTo(other.Minor);
        if (order != 0) return order;
        order = Patch.CompareTo(other.Patch);
        if (order != 0) return order;
        if (_preRelease is null) return other._preRelease is null ? 0 : 1;
        if (other._preRelease is null) return -1;
        for (var index = 0; index < Math.Min(_preRelease.Length, other._preRelease.Length); index++)
        {
            var left = _preRelease[index];
            var right = other._preRelease[index];
            var leftNumeric = left.All(char.IsDigit);
            var rightNumeric = right.All(char.IsDigit);
            if (leftNumeric != rightNumeric) return leftNumeric ? -1 : 1;
            order = leftNumeric
                ? left.Length == right.Length
                    ? string.CompareOrdinal(left, right)
                    : left.Length.CompareTo(right.Length)
                : string.CompareOrdinal(left, right);
            if (order != 0) return order;
        }
        return _preRelease.Length.CompareTo(other._preRelease.Length);
    }

    public override string ToString() => $"{Major}.{Minor}.{Patch}" +
        (_preRelease is null ? string.Empty : "-" + string.Join('.', _preRelease));
}
