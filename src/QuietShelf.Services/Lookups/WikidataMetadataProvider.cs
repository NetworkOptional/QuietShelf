using System.Text.Json;
using System.Text.RegularExpressions;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;

namespace QuietShelf.Services.Lookups;

public sealed partial class WikidataMetadataProvider(INetworkConsentGate consentGate) : IGameMetadataProvider
{
    public string ProviderName => "UPCitemdb + Wikidata (CC0)";

    public async Task<GameMetadataLookupResult?> LookupByBarcodeOrTitleAsync(
        string? barcode,
        string? title,
        GamePlatform? platform,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(barcode))
        {
            GameMetadataLookupResult? upcResult = await LookupUpcItemDbAsync(barcode.Trim(), cancellationToken);
            if (upcResult is not null)
            {
                return upcResult;
            }
        }

        string search = !string.IsNullOrWhiteSpace(title)
            ? title.Trim()
            : !string.IsNullOrWhiteSpace(barcode)
                ? barcode.Trim()
                : string.Empty;

        if (string.IsNullOrWhiteSpace(search))
        {
            return null;
        }

        string encoded = Uri.EscapeDataString(search);
        var targetUri = new Uri(
            $"https://www.wikidata.org/w/api.php?action=wbsearchentities&search={encoded}&language=en&limit=5&format=json");

        using var request = new HttpRequestMessage(HttpMethod.Get, targetUri);
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.UserAgent.ParseAdd("QuietShelf/0.1.0 (+https://networkoptional.com)");

        var context = new NetworkRequestContext(
            NetworkFeatureScope.MetadataLookup,
            targetUri,
            $"Look up open game metadata on Wikidata for {search}");

        using HttpResponseMessage response = await consentGate.SendAsync(request, context, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        return ParseResponse(json);
    }

    private async Task<GameMetadataLookupResult?> LookupUpcItemDbAsync(string barcode, CancellationToken cancellationToken)
    {
        string digits = new([.. barcode.Where(char.IsDigit)]);
        if (digits.Length < 8)
        {
            return null;
        }

        var targetUri = new Uri($"https://api.upcitemdb.com/prod/trial/lookup?upc={Uri.EscapeDataString(digits)}");
        using var request = new HttpRequestMessage(HttpMethod.Get, targetUri);
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.UserAgent.ParseAdd("QuietShelf/0.1.0 (+https://networkoptional.com)");

        var context = new NetworkRequestContext(
            NetworkFeatureScope.MetadataLookup,
            targetUri,
            $"Look up UPC/EAN {digits} on UPCitemdb");

        using HttpResponseMessage response = await consentGate.SendAsync(request, context, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        return ParseUpcItemDbResponse(json, digits);
    }

    public static GameMetadataLookupResult? ParseUpcItemDbResponse(string json, string digits)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("items", out JsonElement items) ||
                items.ValueKind != JsonValueKind.Array ||
                items.GetArrayLength() == 0)
            {
                return null;
            }

            JsonElement first = items[0];
            string? rawTitle = first.TryGetProperty("title", out JsonElement t) && t.ValueKind == JsonValueKind.String
                ? t.GetString()
                : null;
            string? description = first.TryGetProperty("description", out JsonElement d) && d.ValueKind == JsonValueKind.String
                ? d.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(rawTitle))
            {
                return null;
            }

            GamePlatform? detectedPlatform = DetectPlatform(rawTitle) ?? DetectPlatform(description);
            (string cleanTitle, string? edition) = CleanRetailTitle(rawTitle);

            return new GameMetadataLookupResult(
                SourceName: "UPCitemdb",
                Title: cleanTitle,
                Description: string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                ReleaseDate: null,
                PlayerCount: null,
                SourceUrl: new Uri($"https://www.upcitemdb.com/upc/{digits}"),
                Platform: detectedPlatform,
                Edition: edition);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static GameMetadataLookupResult? ParseResponse(string json)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("search", out JsonElement search) ||
                search.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            JsonElement? chosen = null;
            foreach (JsonElement item in search.EnumerateArray())
            {
                string desc = item.TryGetProperty("description", out JsonElement d) && d.ValueKind == JsonValueKind.String
                    ? d.GetString() ?? string.Empty
                    : string.Empty;

                if (desc.Contains("video game", StringComparison.OrdinalIgnoreCase))
                {
                    chosen = item;
                    break;
                }

                chosen ??= item;
            }

            if (chosen is null)
            {
                return null;
            }

            JsonElement match = chosen.Value;
            string? label = match.TryGetProperty("label", out JsonElement l) && l.ValueKind == JsonValueKind.String
                ? l.GetString()
                : null;
            string? description = match.TryGetProperty("description", out JsonElement descProp) && descProp.ValueKind == JsonValueKind.String
                ? descProp.GetString()
                : null;
            string? id = match.TryGetProperty("id", out JsonElement idProp) && idProp.ValueKind == JsonValueKind.String
                ? idProp.GetString()
                : null;

            Uri? sourceUrl = !string.IsNullOrWhiteSpace(id)
                ? new Uri($"https://www.wikidata.org/wiki/{id}")
                : new Uri("https://www.wikidata.org");

            return new GameMetadataLookupResult(
                SourceName: "Wikidata (CC0)",
                Title: label,
                Description: description,
                ReleaseDate: null,
                PlayerCount: null,
                SourceUrl: sourceUrl);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static GamePlatform? DetectPlatform(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (text.Contains("Switch 2", StringComparison.OrdinalIgnoreCase))
        {
            return GamePlatform.Switch2;
        }

        if (text.Contains("Nintendo Switch", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Switch", StringComparison.OrdinalIgnoreCase))
        {
            return GamePlatform.Switch;
        }

        if (text.Contains("PlayStation 5", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("PS5", StringComparison.OrdinalIgnoreCase))
        {
            return GamePlatform.PS5;
        }

        if (text.Contains("PlayStation 4", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("PS4", StringComparison.OrdinalIgnoreCase))
        {
            return GamePlatform.PS4;
        }

        if (text.Contains("Xbox Series", StringComparison.OrdinalIgnoreCase))
        {
            return GamePlatform.XboxSeriesXS;
        }

        if (text.Contains("Xbox One", StringComparison.OrdinalIgnoreCase))
        {
            return GamePlatform.XboxOne;
        }

        return null;
    }

    private static (string CleanTitle, string? Edition) CleanRetailTitle(string rawTitle)
    {
        string working = PlatformSuffixRegex().Replace(rawTitle, string.Empty).Trim();
        string? edition = null;

        Match editionMatch = EditionRegex().Match(working);
        if (editionMatch.Success)
        {
            edition = editionMatch.Value.Trim();
            working = working[..editionMatch.Index].Trim(' ', '-', ':', '|');
        }

        working = working.Trim(' ', '-', ':', '|');
        return (string.IsNullOrWhiteSpace(working) ? rawTitle.Trim() : working, edition);
    }

    [GeneratedRegex(@"\s*[-:|(]?\s*(PlayStation\s*[45]|PS[45]|Nintendo\s+Switch\s*2?|Switch\s*2?|Xbox\s+Series\s*X\|?S?|Xbox\s+One)\s*\)?$", RegexOptions.IgnoreCase)]
    private static partial Regex PlatformSuffixRegex();

    [GeneratedRegex(@"\b(Standard|Deluxe|Collector'?s|Ultimate|Complete|Limited|Steelbook|Game of the Year|GOTY)\s+Edition\b", RegexOptions.IgnoreCase)]
    private static partial Regex EditionRegex();
}
