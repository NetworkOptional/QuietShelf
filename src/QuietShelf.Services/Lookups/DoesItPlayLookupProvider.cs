using System.Text.Json;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;

namespace QuietShelf.Services.Lookups;

public sealed class DoesItPlayLookupProvider(INetworkConsentGate consentGate) : IPreservationLookupProvider
{
    public string ProviderName => "DoesItPlay.org";

    public async Task<PreservationLookupResult?> LookupAsync(
        string title,
        GamePlatform platform,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        string platformSlug = platform switch
        {
            GamePlatform.PS4 => "PS4",
            GamePlatform.PS5 => "PS5",
            GamePlatform.Switch => "Switch",
            GamePlatform.Switch2 => "Switch 2",
            GamePlatform.XboxOne => "Xbox One",
            GamePlatform.XboxSeriesXS => "Xbox Series",
            _ => string.Empty
        };

        string query = Uri.EscapeDataString(title.Trim());
        var targetUri = new Uri($"https://www.doesitplay.org/api/games?search={query}");

        using var request = new HttpRequestMessage(HttpMethod.Get, targetUri);
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.UserAgent.ParseAdd("QuietShelf/0.1.0 (+https://networkoptional.com)");

        var context = new NetworkRequestContext(
            NetworkFeatureScope.DoesItPlayLookup,
            targetUri,
            $"Check DoesItPlay preservation record for {title.Trim()}");

        using HttpResponseMessage response = await consentGate.SendAsync(request, context, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        return ParseResponse(json, title, platformSlug);
    }

    public static PreservationLookupResult? ParseResponse(string json, string title, string platformSlug)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            JsonElement items = root.ValueKind == JsonValueKind.Array
                ? root
                : root.TryGetProperty("results", out JsonElement r) && r.ValueKind == JsonValueKind.Array
                    ? r
                    : default;

            if (items.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            JsonElement? bestMatch = null;
            foreach (JsonElement item in items.EnumerateArray())
            {
                string itemTitle = GetString(item, "title") ?? GetString(item, "name") ?? string.Empty;
                string itemPlatform = GetString(item, "platform") ?? string.Empty;

                if (string.Equals(itemTitle, title.Trim(), StringComparison.OrdinalIgnoreCase) &&
                    (string.IsNullOrEmpty(platformSlug) ||
                     itemPlatform.Contains(platformSlug, StringComparison.OrdinalIgnoreCase)))
                {
                    bestMatch = item;
                    break;
                }

                bestMatch ??= item;
            }

            if (bestMatch is null)
            {
                return null;
            }

            JsonElement match = bestMatch.Value;
            PreservationStatus offline = ParseStatus(GetString(match, "offlinePlayable") ?? GetString(match, "offline"));
            PreservationStatus download = ParseStatus(GetString(match, "downloadRequired") ?? GetString(match, "patchRequired"));
            PreservationStatus account = ParseStatus(GetString(match, "accountRequired"));
            string? notes = GetString(match, "notes") ?? GetString(match, "summary");
            string? urlText = GetString(match, "url");
            Uri? sourceUrl = Uri.TryCreate(urlText, UriKind.Absolute, out Uri? parsedUrl)
                ? parsedUrl
                : new Uri("https://www.doesitplay.org");

            return new PreservationLookupResult(
                SourceName: "DoesItPlay.org",
                OfflinePlayable: offline,
                DownloadOrPatchRequired: download,
                AccountRequired: account,
                Notes: notes,
                SourceUrl: sourceUrl);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out JsonElement prop))
        {
            return prop.ValueKind switch
            {
                JsonValueKind.String => prop.GetString(),
                JsonValueKind.True => "Yes",
                JsonValueKind.False => "No",
                _ => null
            };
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
            "PARTIAL" => PreservationStatus.Partial,
            _ => PreservationStatus.Unknown
        };
    }
}
