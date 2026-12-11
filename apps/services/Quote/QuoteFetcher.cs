using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Quote.Records;

namespace Quote;

public sealed class QuoteFetcher(HttpClient http)
{
    private sealed record ZenResponse(
        [property: JsonPropertyName("q")] string Q,
        [property: JsonPropertyName("a")] string A);

    /// <summary>Today's quote, or null when ZenQuotes sent none; throws when it can't be fetched.</summary>
    public async Task<QuoteItem?> FetchAsync(CancellationToken ct = default)
    {
        var items = await http.GetFromJsonAsync<ZenResponse[]>("https://zenquotes.io/api/today", ct);
        var first = items?.FirstOrDefault();
        return first is null ? null : new QuoteItem(first.Q, first.A);
    }
}
