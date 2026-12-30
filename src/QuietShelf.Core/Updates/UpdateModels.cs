using System.Text.Json.Serialization;

namespace QuietShelf.Core.Updates;

public static class UpdateConstants
{
    public const string ReleasesApiUrl = "https://api.github.com/repos/NetworkOptional/QuietShelf/releases?per_page=20";

    /// <summary>
    /// Off, daily (1440 min) or weekly (10080 min). Manual checks always work when consent is granted.
    /// </summary>
    public static readonly int[] AllowedIntervalsMinutes = [0, 1440, 10080];
}

public sealed record UpdateState(
    string Current,
    string? Latest,
    string? Url,
    long CheckedAt,
    bool Newer,
    string? Error);

public sealed class UpdateFile
{
    [JsonPropertyName("consent")]
    public bool? Consent { get; set; }

    [JsonPropertyName("interval_minutes")]
    public int IntervalMinutes { get; set; }

    [JsonPropertyName("checked_at")]
    public long CheckedAt { get; set; }

    [JsonPropertyName("latest")]
    public string? Latest { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }

    [JsonPropertyName("newer")]
    public bool Newer { get; set; }
}

public sealed record UpdateCheckResult(
    bool Succeeded,
    string? LatestVersion,
    string? ReleaseUrl,
    bool IsNewer,
    string? Error);
