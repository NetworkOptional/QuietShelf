using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;

namespace QuietShelf.Services.Lookups;

public sealed partial class DoesItPlayLookupProvider(INetworkConsentGate consentGate) : IPreservationLookupProvider
{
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
            GamePlatform.XboxSeriesXS => "xsx",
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
        string? relativeGameUrl = FindBestGameUrl(searchJson, title, platformCode);
        if (string.IsNullOrWhiteSpace(relativeGameUrl))
        {
            return null;
        }

        var detailUri = new Uri(new Uri("https://www.doesitplay.org/"), relativeGameUrl.TrimStart('/'));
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
        return ParseDetailHtml(html, detailUri);
    }

    public static string? FindBestGameUrl(string searchJson, string title, string platformCode)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(searchJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
            {
                return null;
            }

            string normalizedTitle = title.Trim();
            string? exactTitleAndPlatform = null;
            string? platformOnly = null;
            string? exactTitleOnly = null;
            string? fallback = null;

            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                string? url = GetString(item, "url");
                if (string.IsNullOrWhiteSpace(url))
                {
                    continue;
                }

                fallback ??= url;
                string itemTitle = GetString(item, "title") ?? string.Empty;
                string itemPlatformCode = GetString(item, "platformCode") ?? string.Empty;

                bool titleMatches = string.Equals(itemTitle, normalizedTitle, StringComparison.OrdinalIgnoreCase);
                bool platformMatches = !string.IsNullOrEmpty(platformCode) &&
                                       string.Equals(itemPlatformCode, platformCode, StringComparison.OrdinalIgnoreCase);

                if (titleMatches && platformMatches)
                {
                    exactTitleAndPlatform = url;
                    break;
                }

                if (platformMatches && itemTitle.Contains(normalizedTitle, StringComparison.OrdinalIgnoreCase))
                {
                    platformOnly ??= url;
                }

                if (titleMatches)
                {
                    exactTitleOnly ??= url;
                }
            }

            return exactTitleAndPlatform ?? platformOnly ?? exactTitleOnly ?? fallback;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static PreservationLookupResult? ParseDetailHtml(string html, Uri sourceUrl)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        PreservationStatus offline = ExtractGroupStatus(html, "playoffline");
        PreservationStatus download = ExtractGroupStatus(html, "requiredownload");
        PreservationStatus account = ExtractGroupStatus(html, "requireaccount");

        string? notes = null;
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
            }
        }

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
            SourceUrl: sourceUrl);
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
}
