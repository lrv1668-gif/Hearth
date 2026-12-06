using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Quote.Records;

namespace Quote;

public sealed class QuoteFetcher(HttpClient http, ILogger<QuoteFetcher> logger)
{
    private sealed record ZenResponse(
        [property: JsonPropertyName("q")] string Q,
        [property: JsonPropertyName("a")] string A);

    public async Task<QuoteItem?> FetchAsync(CancellationToken ct = default)
    {
        try
        {
            var items = await http.GetFromJsonAsync<ZenResponse[]>("https://zenquotes.io/api/today", ct);
            var first = items?.FirstOrDefault();
            return first is null ? null : new QuoteItem(first.Q, first.A);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to fetch daily quote from ZenQuotes");
            return null;
        }
    }
}
