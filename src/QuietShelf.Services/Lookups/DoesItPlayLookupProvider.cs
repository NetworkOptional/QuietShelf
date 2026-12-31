using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;

namespace QuietShelf.Services.Lookups;

/// <summary>
/// Queries DoesItPlay.org search and test-report pages behind INetworkConsentGate to propose physical preservation verdicts.
/// </summary>
public sealed partial class DoesItPlayLookupProvider(INetworkConsentGate consentGate) : IPreservationLookupProvider
{
    public sealed record SearchHit(
        string RelativeUrl,
        string? Region,
        string? TestedOn,
        string? CoverId,
        DateOnly? DateAdded);

    public string ProviderName => "DoesItPlay.org";

    public async Task<PreservationLookupResult?> LookupAsync(
        string title,
        GamePlatform platform,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length < 3)
        {
            return null;
        }

        string platformCode = platform switch
        {
            GamePlatform.PS4 => "ps4",
            GamePlatform.PS5 => "ps5",
            GamePlatform.Switch => "switch",
            GamePlatform.Switch2 => "switch2",
            GamePlatform.XboxOne => "xone",
            GamePlatform.XboxSeriesXS => "seriesx",
            _ => string.Empty
        };

        string query = Uri.EscapeDataString(title.Trim().Replace("/", "%GG", StringComparison.Ordinal));
        var searchUri = new Uri($"https://www.doesitplay.org/search?q={query}");

        using var searchRequest = new HttpRequestMessage(HttpMethod.Get, searchUri);
        searchRequest.Headers.Accept.ParseAdd("application/json");
        searchRequest.Headers.UserAgent.ParseAdd("QuietShelf/0.1.0 (+https://networkoptional.com)");

        var searchContext = new NetworkRequestContext(
            NetworkFeatureScope.DoesItPlayLookup,
            searchUri,
            $"Search DoesItPlay.org for {title.Trim()}");

        using HttpResponseMessage searchResponse = await consentGate.SendAsync(searchRequest, searchContext, cancellationToken);
        if (!searchResponse.IsSuccessStatusCode)
        {
            return null;
        }

        string searchJson = await searchResponse.Content.ReadAsStringAsync(cancellationToken);
        SearchHit? hit = FindBestSearchHit(searchJson, title, platformCode);
        if (hit is null)
        {
            return null;
        }

        var detailUri = new Uri(new Uri("https://www.doesitplay.org/"), hit.RelativeUrl.TrimStart('/'));
        using var detailRequest = new HttpRequestMessage(HttpMethod.Get, detailUri);
        detailRequest.Headers.Accept.ParseAdd("text/html");
        detailRequest.Headers.UserAgent.ParseAdd("QuietShelf/0.1.0 (+https://networkoptional.com)");

        var detailContext = new NetworkRequestContext(
            NetworkFeatureScope.DoesItPlayLookup,
            detailUri,
            $"Read DoesItPlay.org test report for {title.Trim()}");

        using HttpResponseMessage detailResponse = await consentGate.SendAsync(detailRequest, detailContext, cancellationToken);
        if (!detailResponse.IsSuccessStatusCode)
        {
            return null;
        }

        string html = await detailResponse.Content.ReadAsStringAsync(cancellationToken);
        return ParseDetailHtml(html, detailUri, hit);
    }

    public static string? FindBestGameUrl(string searchJson, string title, string platformCode)
        => FindBestSearchHit(searchJson, title, platformCode)?.RelativeUrl;

    public static SearchHit? FindBestSearchHit(string searchJson, string title, string platformCode)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(searchJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
            {
                return null;
            }

            string normalizedTitle = title.Trim();
            SearchHit? exactTitleAndPlatform = null;
            SearchHit? platformOnly = null;
            SearchHit? exactTitleOnly = null;
            SearchHit? fallback = null;

            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                string? url = GetString(item, "url");
                if (string.IsNullOrWhiteSpace(url))
                {
                    continue;
                }

                string? dateAddedText = GetString(item, "dateAdded");
                DateOnly? dateAdded = null;
                if (!string.IsNullOrWhiteSpace(dateAddedText) && dateAddedText.Length >= 10 &&
                    DateOnly.TryParseExact(dateAddedText[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsedDate))
                {
                    dateAdded = parsedDate;
                }

                var hit = new SearchHit(
                    RelativeUrl: url,
                    Region: GetString(item, "region"),
                    TestedOn: GetString(item, "testedOn"),
                    CoverId: GetString(item, "cover"),
                    DateAdded: dateAdded);

                fallback ??= hit;
                string itemTitle = GetString(item, "title") ?? string.Empty;
                string itemPlatformCode = GetString(item, "platformCode") ?? string.Empty;

                bool titleMatches = string.Equals(itemTitle, normalizedTitle, StringComparison.OrdinalIgnoreCase);
                bool platformMatches = !string.IsNullOrEmpty(platformCode) &&
                                       (string.Equals(itemPlatformCode, platformCode, StringComparison.OrdinalIgnoreCase) ||
                                        ((platformCode is "seriesx" or "xone") &&
                                         string.Equals(itemPlatformCode, "xseriesone", StringComparison.OrdinalIgnoreCase)));

                if (titleMatches && platformMatches)
                {
                    exactTitleAndPlatform = hit;
                    break;
                }

                if (platformMatches && itemTitle.Contains(normalizedTitle, StringComparison.OrdinalIgnoreCase))
                {
                    platformOnly ??= hit;
                }

                if (titleMatches)
                {
                    exactTitleOnly ??= hit;
                }
            }

            return exactTitleAndPlatform ?? platformOnly ?? exactTitleOnly ?? fallback;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static PreservationLookupResult? ParseDetailHtml(string html, Uri sourceUrl, SearchHit? hit = null)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        PreservationStatus offline = ExtractGroupStatus(html, "playoffline");
        PreservationStatus download = ExtractGroupStatus(html, "requiredownload");
        PreservationStatus account = ExtractGroupStatus(html, "requireaccount");

        string? notes = null;
        string? playerCount = null;
        MultiplayerMode? multiplayerMode = null;
        string? mediaRevision = null;
        string? dlcStatus = null;
        string? trophyNotes = null;

        Match commentsMatch = CommentsRegex().Match(html);
        if (commentsMatch.Success)
        {
            string raw = commentsMatch.Groups[1].Value;
            raw = BrTagRegex().Replace(raw, "\n");
            raw = HtmlTagRegex().Replace(raw, string.Empty);
            raw = WebUtility.HtmlDecode(raw).Trim();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                notes = raw;
                ExtractStructuredDetailsFromNotes(
                    raw,
                    out playerCount,
                    out multiplayerMode,
                    out mediaRevision,
                    out dlcStatus,
                    out trophyNotes);
            }
        }

        string? backwardCompat = !string.IsNullOrWhiteSpace(hit?.TestedOn) &&
                                 hit.TestedOn.Contains("BC", StringComparison.OrdinalIgnoreCase)
            ? $"Tested on {hit.TestedOn} (DoesItPlay.org)"
            : null;

        Uri? coverUrl = !string.IsNullOrWhiteSpace(hit?.CoverId)
            ? new Uri($"https://images.igdb.com/igdb/image/upload/t_cover_big/{hit.CoverId}.jpg")
            : null;

        if (offline == PreservationStatus.Unknown &&
            download == PreservationStatus.Unknown &&
            notes is null)
        {
            return null;
        }

        return new PreservationLookupResult(
            SourceName: "DoesItPlay.org",
            OfflinePlayable: offline,
            DownloadOrPatchRequired: download,
            AccountRequired: account,
            Notes: notes,
            SourceUrl: sourceUrl,
            RegionRating: hit?.Region,
            PlayerCount: playerCount,
            MultiplayerMode: multiplayerMode,
            MediaRevision: mediaRevision,
            DlcVoucherStatus: dlcStatus,
            TrophyAchievementNotes: trophyNotes,
            BackwardCompatibilityNotes: backwardCompat,
            LastVerifiedDate: hit?.DateAdded,
            CoverImageUrl: coverUrl);
    }

    private static void ExtractStructuredDetailsFromNotes(
        string notes,
        out string? playerCount,
        out MultiplayerMode? multiplayerMode,
        out string? mediaRevision,
        out string? dlcStatus,
        out string? trophyNotes)
    {
        playerCount = null;
        multiplayerMode = null;
        mediaRevision = null;
        dlcStatus = null;
        trophyNotes = null;

        string[] lines = notes.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string line in lines)
        {
            if (mediaRevision is null)
            {
                Match ver = VersionLineRegex().Match(line);
                if (ver.Success)
                {
                    mediaRevision = ver.Value.Trim().TrimEnd('.');
                }
            }

            if (dlcStatus is null &&
                (line.Contains("DLC", StringComparison.OrdinalIgnoreCase) ||
                 line.Contains("voucher", StringComparison.OrdinalIgnoreCase)))
            {
                dlcStatus = line.TrimEnd('.');
            }

            if (trophyNotes is null &&
                (line.Contains("troph", StringComparison.OrdinalIgnoreCase) ||
                 line.Contains("achievement", StringComparison.OrdinalIgnoreCase)))
            {
                trophyNotes = line.TrimEnd('.');
            }

            if (playerCount is null)
            {
                Match players = PlayersLineRegex().Match(line);
                if (players.Success)
                {
                    playerCount = players.Groups[1].Value.Trim();
                    bool hasOnline = line.Contains("online", StringComparison.OrdinalIgnoreCase);
                    bool hasLocal = line.Contains("co-op", StringComparison.OrdinalIgnoreCase) ||
                                    line.Contains("local", StringComparison.OrdinalIgnoreCase) ||
                                    line.Contains("split", StringComparison.OrdinalIgnoreCase);
                    multiplayerMode = (hasLocal, hasOnline) switch
                    {
                        (true, true) => MultiplayerMode.LocalAndOnline,
                        (true, false) => MultiplayerMode.Local,
                        (false, true) => MultiplayerMode.Online,
                        _ => null
                    };
                }
            }
        }
    }

    private static PreservationStatus ExtractGroupStatus(string html, string cssClass)
    {
        int groupIndex = html.IndexOf(cssClass, StringComparison.OrdinalIgnoreCase);
        if (groupIndex < 0)
        {
            return PreservationStatus.Unknown;
        }

        string slice = html.Substring(groupIndex, Math.Min(600, html.Length - groupIndex));
        Match m = ResultDivRegex().Match(slice);
        if (!m.Success)
        {
            return PreservationStatus.Unknown;
        }

        return ParseStatus(WebUtility.HtmlDecode(m.Groups[1].Value));
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out JsonElement prop) &&
            prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString();
        }

        return null;
    }

    private static PreservationStatus ParseStatus(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return PreservationStatus.Unknown;
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "YES" or "TRUE" => PreservationStatus.Yes,
            "NO" or "FALSE" => PreservationStatus.No,
            "PARTIAL" or "REQUIRED" => PreservationStatus.Partial,
            _ => PreservationStatus.Unknown
        };
    }

    [GeneratedRegex(@"<div\s+class=""result[^""]*"">([^<]+)</div>", RegexOptions.IgnoreCase)]
    private static partial Regex ResultDivRegex();

    [GeneratedRegex(@"<div\s+class=""doesitplay-comments"">.*?<p>(.*?)</p>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex CommentsRegex();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BrTagRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"\b(Version|Rev(?:ision)?)\s+[0-9A-Za-z._-]+(?:\s+on\s+(?:disc|cart(?:ridge)?))?", RegexOptions.IgnoreCase)]
    private static partial Regex VersionLineRegex();

    [GeneratedRegex(@"Number of players:\s*([0-9]+(?:\s*-\s*[0-9]+)?)", RegexOptions.IgnoreCase)]
    private static partial Regex PlayersLineRegex();
}
