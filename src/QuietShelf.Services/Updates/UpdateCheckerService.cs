using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Updates;
using QuietShelf.Core.Versioning;

namespace QuietShelf.Services.Updates;

/// <summary>
/// Update awareness: informs the user when a newer QuietShelf release exists and nothing more.
/// Never downloads and never installs. Follows the unified Network Optional update checker contract.
/// </summary>
public sealed class UpdateCheckerService : IUpdateCheckerService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _dataDirectory;
    private readonly string _currentVersion;
    private readonly INetworkConsentGate _consentGate;
    private readonly Func<long> _nowUnixSeconds;
    private readonly ILogger<UpdateCheckerService>? _logger;
    private readonly Lock _fileLock = new();

    public UpdateCheckerService(
        string dataDirectory,
        string currentVersion,
        INetworkConsentGate consentGate,
        Func<long>? nowUnixSeconds = null,
        ILogger<UpdateCheckerService>? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(currentVersion);
        ArgumentNullException.ThrowIfNull(consentGate);

        _dataDirectory = dataDirectory;
        _currentVersion = currentVersion;
        _consentGate = consentGate;
        _nowUnixSeconds = nowUnixSeconds ?? (() => DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        _logger = logger;
    }

    public string UpdateFilePath => Path.Combine(_dataDirectory, "update.json");

    public UpdateState GetCurrentState()
    {
        UpdateFile file = LoadSettings();
        return StateFrom(file, _currentVersion);
    }

    public UpdateFile LoadSettings()
    {
        lock (_fileLock)
        {
            if (!File.Exists(UpdateFilePath))
            {
                return new UpdateFile();
            }

            try
            {
                string json = File.ReadAllText(UpdateFilePath);
                return JsonSerializer.Deserialize<UpdateFile>(json) ?? new UpdateFile();
            }
            catch
            {
                return new UpdateFile();
            }
        }
    }

    public void SaveConsentAndInterval(bool? consent, int intervalMinutes)
    {
        if (!UpdateConstants.AllowedIntervalsMinutes.Contains(intervalMinutes))
        {
            throw new ArgumentOutOfRangeException(
                nameof(intervalMinutes),
                $"Interval must be one of: {string.Join(", ", UpdateConstants.AllowedIntervalsMinutes)}.");
        }

        lock (_fileLock)
        {
            UpdateFile file = LoadSettings();
            file.Consent = consent;
            file.IntervalMinutes = intervalMinutes;
            SaveSettingsInternal(file);
        }

        _consentGate.SetScopeAllowed(NetworkFeatureScope.UpdateCheck, consent == true);
    }

    public async Task<UpdateState> CheckNowAsync(CancellationToken cancellationToken = default)
    {
        UpdateCheckResult result = await FetchLatestReleaseAsync(cancellationToken);
        UpdateFile updated = RecordResult(result);
        return StateFrom(updated, _currentVersion);
    }

    public static UpdateState StateFrom(UpdateFile file, string currentVersion)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentException.ThrowIfNullOrWhiteSpace(currentVersion);

        bool newer = file.Newer &&
                     !string.IsNullOrEmpty(file.Latest) &&
                     !string.Equals(file.Latest, currentVersion, StringComparison.Ordinal);

        string? error = string.IsNullOrWhiteSpace(file.Error) ? null : file.Error;
        return new UpdateState(
            Current: currentVersion,
            Latest: file.Latest,
            Url: file.Url,
            CheckedAt: file.CheckedAt,
            Newer: newer,
            Error: error);
    }

    /// <summary>
    /// Decides whether the newest published release is newer than the running version.
    /// Positions in the newest first release listing decide ordering; -dev builds never notify;
    /// off page versions are disambiguated by semantic versioning within the line.
    /// </summary>
    public static bool IsNewer(IReadOnlyList<string> tags, string current)
    {
        ArgumentNullException.ThrowIfNull(tags);
        ArgumentException.ThrowIfNullOrWhiteSpace(current);

        if (tags.Count == 0 ||
            string.Equals(tags[0], current, StringComparison.Ordinal) ||
            current.Contains("-dev", StringComparison.Ordinal))
        {
            return false;
        }

        for (int i = 0; i < tags.Count; i++)
        {
            if (string.Equals(tags[i], current, StringComparison.Ordinal))
            {
                return i > 0;
            }
        }

        if (SemVersion.TryParse(current, out SemVersion? currentVer) &&
            SemVersion.TryParse(tags[0], out SemVersion? latestVer) &&
            currentVer is not null &&
            latestVer is not null)
        {
            return currentVer < latestVer;
        }

        return true;
    }

    public static bool IsAutomaticCheckDue(UpdateFile file, long nowUnixSeconds)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Consent != true || file.IntervalMinutes <= 0)
        {
            return false;
        }

        return file.CheckedAt + (file.IntervalMinutes * 60L) <= nowUnixSeconds;
    }

    public Task RunAutomaticTimerLoopAsync(CancellationToken cancellationToken)
    {
        return Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(60));
            try
            {
                while (await timer.WaitForNextTickAsync(cancellationToken))
                {
                    if (!_consentGate.IsGlobalNetworkEnabled)
                    {
                        continue;
                    }

                    UpdateFile file = LoadSettings();
                    if (!IsAutomaticCheckDue(file, _nowUnixSeconds()))
                    {
                        continue;
                    }

                    await CheckNowAsync(cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                // Clean shutdown.
            }
        }, cancellationToken);
    }

    private async Task<UpdateCheckResult> FetchLatestReleaseAsync(CancellationToken cancellationToken)
    {
        try
        {
            var uri = new Uri(UpdateConstants.ReleasesApiUrl);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

            var context = new NetworkRequestContext(
                NetworkFeatureScope.UpdateCheck,
                uri,
                "Check GitHub releases for a newer version of QuietShelf.");

            using HttpResponseMessage response = await _consentGate.SendAsync(request, context, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    false,
                    null,
                    null,
                    false,
                    $"GitHub answered HTTP {(int)response.StatusCode}");
            }

            await using Stream bodyStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            List<GitHubReleaseDto>? releases = await JsonSerializer.DeserializeAsync<List<GitHubReleaseDto>>(
                bodyStream,
                cancellationToken: cancellationToken);

            if (releases is null)
            {
                return new UpdateCheckResult(false, null, null, false, "GitHub returned an unexpected answer");
            }

            var usable = releases
                .Where(r => !r.Draft && !string.IsNullOrWhiteSpace(r.TagName) && SemVersion.TryParse(r.TagName, out _))
                .ToList();

            if (usable.Count == 0)
            {
                return new UpdateCheckResult(false, null, null, false, "no published releases found");
            }

            var tags = usable
                .Select(r => NormalizeTag(r.TagName!))
                .ToList();

            GitHubReleaseDto newest = usable[0];
            string latestVersion = tags[0];
            bool newer = IsNewer(tags, _currentVersion);

            return new UpdateCheckResult(true, latestVersion, newest.HtmlUrl, newer, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(ex, "Update check failed.");
            return new UpdateCheckResult(false, null, null, false, $"the update check could not reach GitHub: {ex.Message}");
        }
    }

    private UpdateFile RecordResult(UpdateCheckResult result)
    {
        lock (_fileLock)
        {
            UpdateFile file = LoadSettings();
            file.CheckedAt = _nowUnixSeconds();

            if (result.Succeeded)
            {
                file.Latest = result.LatestVersion;
                file.Url = result.ReleaseUrl;
                file.Error = null;
                file.Newer = result.IsNewer;
            }
            else
            {
                file.Error = result.Error;
            }

            SaveSettingsInternal(file);
            return file;
        }
    }

    private void SaveSettingsInternal(UpdateFile file)
    {
        Directory.CreateDirectory(_dataDirectory);
        string tmpPath = UpdateFilePath + ".tmp";
        string json = JsonSerializer.Serialize(file, JsonOptions);
        File.WriteAllText(tmpPath, json);
        File.Move(tmpPath, UpdateFilePath, overwrite: true);
    }

    private static string NormalizeTag(string tag)
    {
        string trimmed = tag.Trim();
        return trimmed.StartsWith('v') || trimmed.StartsWith('V') ? trimmed[1..] : trimmed;
    }

    private sealed class GitHubReleaseDto
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; set; }

        [JsonPropertyName("draft")]
        public bool Draft { get; set; }
    }
}
