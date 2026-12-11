using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Calendar.v3;
using Google.Apis.Calendar.v3.Data;
using Google.Apis.Services;
using Google.Apis.Tasks.v1;
using Calendar.Providers;
using Calendar.Records;
using ServiceDefaults;
using ZiggyCreatures.Caching.Fusion;
using GTask = Google.Apis.Tasks.v1.Data.Task;

namespace Calendar.Providers.Google;

public sealed class GoogleCalendarProvider(
    CalendarStore store,
    GoogleAuthService authService,
    IFusionCache cache,
    TimeProvider time,
    ILogger<GoogleCalendarProvider> logger) : ICalendarProvider
{
    private const string Key = GoogleAuthService.ProviderKey;
    private static readonly TimeSpan TokenRefreshBuffer = TimeSpan.FromSeconds(30);

    // Keyed by account alone, like a subscribed calendar: the window only moves at UTC
    // midnight, well inside what a 5-minute-old copy still covers
    internal const string CacheKey = "google:items";

    // Fail-safe keeps the last good copy through a Google outage or a token that stopped
    // refreshing; UpstreamFailures then reports it in Settings → Diagnostics
    private static readonly FusionCacheEntryOptions CacheOptions = new()
    {
        Duration = TimeSpan.FromMinutes(5),
        IsFailSafeEnabled = true,
        FailSafeMaxDuration = TimeSpan.FromDays(1),
        FailSafeThrottleDuration = TimeSpan.FromMinutes(1),
        FactorySoftTimeout = HearthCache.SoftTimeout,
        EagerRefreshThreshold = HearthCache.EagerRefresh,
    };

    public string ProviderKey   => Key;
    // A row that won't decrypt (a lost Data Protection key) reads as signed out, so Settings asks to reconnect
    public bool IsAuthenticated => store.LoadToken(Key) is not null;
    public bool IsConnected     => IsAuthenticated;

    public string GetAuthUrl() => authService.GenerateAuthUrl();

    /// <summary>Saves the new sign-in's tokens and drops the items cached for whoever was signed in before.</summary>
    public async Task HandleCallbackAsync(string code, CancellationToken ct = default)
    {
        await authService.HandleCallbackAsync(code, ct);
        await cache.RemoveAsync(CacheKey, token: ct);
    }

    public void Disconnect()
    {
        store.Clear(Key);
        cache.Remove(CacheKey);
    }

    /// <summary>Makes the next read ask Google again; the old copy stays as the fail-safe.</summary>
    public Task RefreshAsync(CancellationToken ct = default) => cache.ExpireAsync(CacheKey, token: ct).AsTask();

    public async Task<IEnumerable<CalendarItem>> GetItemsAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default)
    {
        try
        {
            return await cache.GetOrSetAsync<List<CalendarItem>>(
                CacheKey, (_, token) => FetchItemsAsync(from, to, token), CacheOptions, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Never fetched successfully since the cache was last cleared
            logger.LogWarning(ex, "Couldn't read Google Calendar; returning no items.");
            return [];
        }
    }

    /// <summary>Events and tasks from Google. Throws on any failure, so the fail-safe keeps the last good copy.</summary>
    private async Task<List<CalendarItem>> FetchItemsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var token = store.LoadToken(Key)
            ?? throw new InvalidOperationException("No Google token stored; reconnect Google Calendar.");
        var accessToken = await EnsureFreshAccessTokenAsync(token, ct);

        var initializer = new BaseClientService.Initializer
        {
            HttpClientInitializer = GoogleCredential.FromAccessToken(accessToken),
            ApplicationName       = "Hearth",
        };

        var eventsTask = FetchCalendarEventsAsync(initializer, from, to, ct);
        var tasksTask  = FetchGoogleTasksAsync(initializer, from, to, ct);
        await Task.WhenAll(eventsTask, tasksTask);

        return [.. eventsTask.Result, .. tasksTask.Result];
    }

    public async Task SetTaskCompletedAsync(
        string taskListId, string taskId, bool completed, CancellationToken ct = default)
    {
        var token = store.LoadToken(Key);
        if (token is null)
        {
            logger.LogWarning("Google token missing; cannot update task completion.");
            return;
        }

        var accessToken = await EnsureFreshAccessTokenAsync(token, ct);

        var svc  = new TasksService(new BaseClientService.Initializer
        {
            HttpClientInitializer = GoogleCredential.FromAccessToken(accessToken),
            ApplicationName       = "Hearth",
        });

        var task = await svc.Tasks.Get(taskListId, taskId).ExecuteAsync(ct);
        task.Status    = completed ? "completed" : "needsAction";
        task.Completed = completed ? time.GetUtcNow().ToString("o") : null;
        await svc.Tasks.Update(task, taskListId, taskId).ExecuteAsync(ct);

        // The next /calendar/items re-fetches from Google
        await RefreshAsync(ct);
    }

    internal static bool NeedsTokenRefresh(DateTimeOffset expiresAt, DateTimeOffset now) =>
        expiresAt <= now + TokenRefreshBuffer;

    private async Task<string> EnsureFreshAccessTokenAsync(CalendarToken token, CancellationToken ct)
    {
        if (!NeedsTokenRefresh(token.ExpiresAt, time.GetUtcNow()))
            return token.AccessToken;

        var flow       = authService.BuildFlow();
        var tokenResp  = new TokenResponse { AccessToken = token.AccessToken, RefreshToken = token.RefreshToken };
        var credential = new UserCredential(flow, "user", tokenResp);

        if (await credential.RefreshTokenAsync(ct))
        {
            var newRefresh = credential.Token.RefreshToken ?? token.RefreshToken;
            var newExpiry  = time.GetUtcNow().AddSeconds(credential.Token.ExpiresInSeconds ?? 3600);
            store.SaveToken(Key, credential.Token.AccessToken, newRefresh, newExpiry);
            return credential.Token.AccessToken;
        }

        throw new InvalidOperationException("Google refused to refresh the access token; reconnect Google Calendar.");
    }

    private static async Task<List<CalendarItem>> FetchCalendarEventsAsync(
        BaseClientService.Initializer initializer,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct)
    {
        var calService = new CalendarService(initializer);
        var req = calService.Events.List("primary");
        req.SingleEvents          = true;
        req.OrderBy               = EventsResource.ListRequest.OrderByEnum.StartTime;
        req.TimeMinDateTimeOffset = from;
        req.TimeMaxDateTimeOffset = to;
        req.MaxResults            = 2500;

        var allItems = new List<Event>();
        do
        {
            var resp = await req.ExecuteAsync(ct);
            allItems.AddRange(resp.Items ?? []);
            req.PageToken = resp.NextPageToken;
        } while (!string.IsNullOrEmpty(req.PageToken));

        return MapCalendarEvents(allItems);
    }

    private static async Task<List<CalendarItem>> FetchGoogleTasksAsync(
        BaseClientService.Initializer initializer,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct)
    {
        var svc = new TasksService(initializer);
        // Fetch all tasks without date filters — Google Tasks stores due dates as midnight UTC
        // ("2026-06-01T00:00:00.000Z"), so using DueMin=UtcNow would exclude every task due
        // "today" because midnight < current time. Filter in-memory instead.
        var req = svc.Tasks.List("@default");
        req.ShowCompleted = true;
        req.ShowHidden    = false;
        req.MaxResults    = 100;

        var allTasks = new List<GTask>();
        do
        {
            var resp = await req.ExecuteAsync(ct);
            allTasks.AddRange(resp.Items ?? []);
            req.PageToken = resp.NextPageToken;
        } while (!string.IsNullOrEmpty(req.PageToken));

        var fromDate = from.UtcDateTime.Date;
        var toDate   = to.UtcDateTime.Date;

        var filtered = allTasks.Where(t =>
        {
            if (t.Due is null) return true; // undated tasks always shown
            return DateTimeOffset.TryParse(t.Due, out var due) &&
                   due.UtcDateTime.Date >= fromDate &&
                   due.UtcDateTime.Date <= toDate;
        }).ToList();

        return MapGoogleTasks(filtered, "@default");
    }

    internal static List<CalendarItem> MapCalendarEvents(IList<Event> items)
    {
        var result = new List<CalendarItem>(items.Count);
        foreach (var e in items)
        {
            if (e.Start is null) continue;

            var isAllDay = e.Start.DateTimeDateTimeOffset is null;
            var start    = isAllDay ? e.Start.Date! : e.Start.DateTimeDateTimeOffset!.Value.ToString("o");
            var end      = isAllDay
                ? (e.End?.Date ?? e.Start.Date!)
                : (e.End?.DateTimeDateTimeOffset?.ToString("o") ?? start);

            result.Add(new CalendarItem(
                Kind:         "event",
                Id:           e.Id ?? Guid.NewGuid().ToString(),
                Title:        e.Summary ?? "(No title)",
                Description:  e.Description,
                Location:     e.Location,
                Start:        start,
                End:          end,
                IsAllDay:     isAllDay,
                CalendarName: null,
                Provider:     Key,
                IsCompleted:  null,
                TaskListId:   null,
                HtmlLink:     e.HtmlLink));
        }
        return result;
    }

    internal static List<CalendarItem> MapGoogleTasks(
        IList<GTask> tasks, string taskListId)
    {
        var result = new List<CalendarItem>(tasks.Count);
        foreach (var t in tasks)
        {
            if (t.Id is null) continue;

            // Google sends RFC 3339 ("2026-06-01T00:00:00.000Z"); anything shorter has no usable date
            var start = t.Due is { Length: >= 10 } due ? due[..10] : null;

            result.Add(new CalendarItem(
                Kind:         "task",
                Id:           t.Id,
                Title:        t.Title ?? "(No title)",
                Description:  t.Notes,
                Location:     null,
                Start:        start,
                End:          null,
                IsAllDay:     true,
                CalendarName: null,
                Provider:     Key,
                IsCompleted:  t.Status == "completed",
                TaskListId:   taskListId,
                HtmlLink:     "https://tasks.google.com/"));
        }
        return result;
    }
}
