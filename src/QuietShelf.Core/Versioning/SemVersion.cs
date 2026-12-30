using System.Globalization;

namespace QuietShelf.Core.Versioning;

/// <summary>
/// Strict Semantic Versioning 2.0.0 parser and comparer used by the unified update checker.
/// </summary>
public sealed record SemVersion(
    int Major,
    int Minor,
    int Patch,
    string? PreRelease = null,
    string? BuildMetadata = null) : IComparable<SemVersion>
{
    public static bool TryParse(string? input, out SemVersion? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        string trimmed = input.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V'))
        {
            trimmed = trimmed[1..];
        }

        string? build = null;
        int plusIndex = trimmed.IndexOf('+', StringComparison.Ordinal);
        if (plusIndex >= 0)
        {
            build = trimmed[(plusIndex + 1)..];
            if (string.IsNullOrEmpty(build))
            {
                return false;
            }

            trimmed = trimmed[..plusIndex];
        }

        string? preRelease = null;
        int dashIndex = trimmed.IndexOf('-', StringComparison.Ordinal);
        if (dashIndex >= 0)
        {
            preRelease = trimmed[(dashIndex + 1)..];
            if (string.IsNullOrEmpty(preRelease))
            {
                return false;
            }

            trimmed = trimmed[..dashIndex];
        }

        string[] coreParts = trimmed.Split('.');
        if (coreParts.Length != 3)
        {
            return false;
        }

        if (!TryParseNumericSegment(coreParts[0], out int major) ||
            !TryParseNumericSegment(coreParts[1], out int minor) ||
            !TryParseNumericSegment(coreParts[2], out int patch))
        {
            return false;
        }

        if (preRelease is not null)
        {
            string[] preParts = preRelease.Split('.');
            foreach (string part in preParts)
            {
                if (string.IsNullOrEmpty(part))
                {
                    return false;
                }

                if (IsAllDigits(part) && part.Length > 1 && part[0] == '0')
                {
                    return false;
                }

                foreach (char ch in part)
                {
                    if (!char.IsAsciiLetterOrDigit(ch) && ch != '-')
                    {
                        return false;
                    }
                }
            }
        }

        version = new SemVersion(major, minor, patch, preRelease, build);
        return true;
    }

    public int CompareTo(SemVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        int cmp = Major.CompareTo(other.Major);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = Minor.CompareTo(other.Minor);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = Patch.CompareTo(other.Patch);
        if (cmp != 0)
        {
            return cmp;
        }

        if (PreRelease is null && other.PreRelease is null)
        {
            return 0;
        }

        if (PreRelease is null)
        {
            return 1;
        }

        if (other.PreRelease is null)
        {
            return -1;
        }

        string[] left = PreRelease.Split('.');
        string[] right = other.PreRelease.Split('.');
        int count = Math.Min(left.Length, right.Length);

        for (int i = 0; i < count; i++)
        {
            bool leftNum = IsAllDigits(left[i]);
            bool rightNum = IsAllDigits(right[i]);

            if (leftNum && rightNum)
            {
                long l = long.Parse(left[i], CultureInfo.InvariantCulture);
                long r = long.Parse(right[i], CultureInfo.InvariantCulture);
                cmp = l.CompareTo(r);
            }
            else if (leftNum)
            {
                cmp = -1;
            }
            else if (rightNum)
            {
                cmp = 1;
            }
            else
            {
                cmp = string.CompareOrdinal(left[i], right[i]);
            }

            if (cmp != 0)
            {
                return cmp;
            }
        }

        return left.Length.CompareTo(right.Length);
    }

    public static bool operator <(SemVersion left, SemVersion right) => left.CompareTo(right) < 0;
    public static bool operator >(SemVersion left, SemVersion right) => left.CompareTo(right) > 0;
    public static bool operator <=(SemVersion left, SemVersion right) => left.CompareTo(right) <= 0;
    public static bool operator >=(SemVersion left, SemVersion right) => left.CompareTo(right) >= 0;

    public override string ToString()
    {
        string core = $"{Major}.{Minor}.{Patch}";
        if (PreRelease is not null)
        {
            core += $"-{PreRelease}";
        }

        if (BuildMetadata is not null)
        {
            core += $"+{BuildMetadata}";
        }

        return core;
    }

    private static bool TryParseNumericSegment(string segment, out int value)
    {
        value = 0;
        if (string.IsNullOrEmpty(segment) || !IsAllDigits(segment))
        {
            return false;
        }

        if (segment.Length > 1 && segment[0] == '0')
        {
            return false;
        }

        return int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static bool IsAllDigits(string text)
    {
        foreach (char ch in text)
        {
            if (!char.IsAsciiDigit(ch))
            {
                return false;
            }
        }

        return text.Length > 0;
    }
}
