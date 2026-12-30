using System.Text.Json;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;

namespace QuietShelf.Services.Lookups;

public sealed class WikidataMetadataProvider(INetworkConsentGate consentGate) : IGameMetadataProvider
{
    public string ProviderName => "Wikidata (CC0)";

    public async Task<GameMetadataLookupResult?> LookupByBarcodeOrTitleAsync(
        string? barcode,
        string? title,
        GamePlatform? platform,
        CancellationToken cancellationToken = default)
    {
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
}
