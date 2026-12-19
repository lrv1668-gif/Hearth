using Calendar;
using Calendar.Providers;
using Calendar.Providers.Google;
using Calendar.Providers.Ics;
using Calendar.Records;
using Google.Apis.Auth.OAuth2.Responses;
using ServiceDefaults;

namespace Calendar.Extensions;

public static class WebApplicationExtensions
{
    public static void InitializeWebAppForCalendar(this WebApplication app)
    {
        app.Services.GetRequiredService<CalendarStore>().Migrate();
        app.Services.GetRequiredService<IcsFeedStore>().Migrate();
        app.AddCalendarEndpoints();
        app.MapHearthHealth("calendar");
    }

    private static void AddCalendarEndpoints(this WebApplication app)
    {
        // GET /calendar/google/auth
        // Validates required env vars (CLAUDE.md: LogError + 503 if any missing).
        // Generates CSRF state token (10-min expiry), redirects to Google consent page.
        app.MapGet("/calendar/google/auth", (
            GoogleCalendarProvider provider,
            IConfiguration config,
            ILogger<GoogleCalendarProvider> logger) =>
        {
            if (config.RequireOrFail(
                    logger,
                    missing => Results.Json(new { error = $"{missing[0]} not configured" }, statusCode: StatusCodes.Status503ServiceUnavailable),
                    "GOOGLE_CLIENT_ID", "GOOGLE_CLIENT_SECRET", "GOOGLE_REDIRECT_URI") is { } configError)
            {
                return configError;
            }

            return Results.Redirect(provider.GetAuthUrl());
        });

        // GET /calendar/google/callback
        // Validates CSRF state, exchanges code for tokens, redirects to frontend. When Google
        // refuses (consent declined, or a rejected client secret) it redirects to Settings →
        // Connections with ?calendar_error=<Google's error code> rather than failing with a 500.
        app.MapGet("/calendar/google/callback", async (
            string? code,
            string? state,
            string? error,
            GoogleAuthService authService,
            GoogleCalendarProvider provider,
            IConfiguration config) =>
        {
            if (state is null || !authService.ValidateAndConsumeState(state))
                return Results.BadRequest(new { error = "Invalid or expired state token" });

            if (error is not null || code is null)
            {
                app.Logger.LogWarning("Google sign-in was not completed: {Error}", error ?? "no code");
                return Results.Redirect(GoogleAuthService.ConnectionsErrorUrl(config["FRONTEND_URL"], error ?? "no_code"));
            }

            try
            {
                await provider.HandleCallbackAsync(code);
            }
            catch (TokenResponseException ex)
            {
                // e.g. invalid_client: GOOGLE_CLIENT_SECRET doesn't match GOOGLE_CLIENT_ID in Google Cloud Console
                app.Logger.LogError(ex, "Google rejected the token exchange: {Error} — {Description}",
                    ex.Error.Error, ex.Error.ErrorDescription);
                return Results.Redirect(GoogleAuthService.ConnectionsErrorUrl(config["FRONTEND_URL"], ex.Error.Error ?? "token_exchange_failed"));
            }

            return Results.Redirect(config["FRONTEND_URL"] ?? "/");
        });

        // GET /calendar/google/status → { authenticated: bool }
        app.MapGet("/calendar/google/status", (GoogleCalendarProvider provider) =>
            Results.Ok(new CalendarStatusResponse(provider.IsAuthenticated)));

        // DELETE /calendar/google/auth — clears token + item cache, returns 204
        app.MapDelete("/calendar/google/auth", (GoogleCalendarProvider provider) =>
        {
            provider.Disconnect();
            return Results.NoContent();
        });

        // GET /calendar/items — aggregates across all connected providers.
        // GetItemsAsync catches all exceptions internally and returns empty on failure,
        // so no outer try/catch is needed here.
        app.MapGet("/calendar/items", async (
            IEnumerable<ICalendarProvider> providers,
            HomeLocationClient home,
            TimeProvider clock,
            CancellationToken ct) =>
        {
            // Start at midnight UTC yesterday rather than "now", so events that already ended today
            // stay on the calendar; the extra day covers the viewer's local "today" beginning before
            // UTC midnight. 60 days ahead fills the month grid through next month.
            var today = new DateTimeOffset(clock.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
            var from  = today.AddDays(-1);
            var to    = today.AddDays(60);

            var fetches = providers
                .Where(p => p.IsConnected)
                .Select(p => p.GetItemsAsync(from, to, ct));

            var all = await Task.WhenAll(fetches);

            // Each item says which household-local days it occurs on, so a multi-day event is
            // filed under every one of them. Without a household zone, a time's own offset decides.
            var zoneId = (await home.GetAsync(ct)).TimeZone;
            TimeZoneInfo? zone = zoneId is { Length: > 0 } && TimeZoneInfo.TryFindSystemTimeZoneById(zoneId, out var found) ? found : null;
            var firstDay = HouseholdDay.Today(from, zone ?? TimeZoneInfo.Utc);
            var lastDay  = HouseholdDay.Today(to, zone ?? TimeZoneInfo.Utc);

            return Results.Ok(all
                .SelectMany(e => e)
                .Select(i => i with { Days = CalendarDays.For(i, zone, firstDay, lastDay) })
                .ToList());
        });

        // POST /calendar/items/refresh — the next /calendar/items asks every provider again
        // instead of serving its cached copy.
        app.MapPost("/calendar/items/refresh", async (
            GoogleCalendarProvider google,
            IcsCalendarProvider ics,
            CancellationToken ct) =>
        {
            await google.RefreshAsync(ct);
            await ics.RefreshAsync(ct);
            return Results.NoContent();
        });

        // GET /calendar/ics/feeds — the calendars subscribed to by link. Only each link's host
        // is returned: the link itself is a secret and never leaves the service.
        app.MapGet("/calendar/ics/feeds", (IcsCalendarProvider ics) =>
            Results.Ok(ics.Feeds.Select(ToResponse).ToList()));

        // POST /calendar/ics/feeds — body { "name": string?, "url": string }. Reads the link once
        // (public addresses only, webcal:// as https://) and subscribes; 400 { error } says why not.
        app.MapPost("/calendar/ics/feeds", async (
            AddIcsFeedRequest body,
            IcsCalendarProvider ics,
            CancellationToken ct) =>
        {
            try
            {
                var feed = await ics.AddFeedAsync(body.Name, body.Url, ct);
                return Results.Created($"/calendar/ics/feeds/{feed.Id}", ToResponse(feed));
            }
            catch (IcsFeedException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        // DELETE /calendar/ics/feeds/{id} — unsubscribes and drops the calendar's cached items
        app.MapDelete("/calendar/ics/feeds/{id}", async (string id, IcsCalendarProvider ics, CancellationToken ct) =>
            await ics.RemoveFeedAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        // POST /calendar/google/refresh — expires the cached items, so the next /calendar/items
        // asks Google again; the old copy stays as the fail-safe until it answers.
        app.MapPost("/calendar/google/refresh", async (
            GoogleCalendarProvider provider,
            CancellationToken ct) =>
        {
            if (!provider.IsAuthenticated)
                return Results.Unauthorized();

            await provider.RefreshAsync(ct);
            return Results.NoContent();
        });

        // PATCH /calendar/google/tasks/{taskListId}/{taskId}
        // Body: { "completed": bool }
        // Updates completion state in Google Tasks and invalidates the items cache.
        app.MapPatch("/calendar/google/tasks/{taskListId}/{taskId}", async (
            string taskListId,
            string taskId,
            ToggleTaskRequest body,
            GoogleCalendarProvider provider,
            CancellationToken ct) =>
        {
            if (!provider.IsAuthenticated)
                return Results.Unauthorized();

            try
            {
                await provider.SetTaskCompletedAsync(taskListId, taskId, body.Completed, ct);
                return Results.NoContent();
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                app.Logger.LogError(ex, "Failed to update task {TaskListId}/{TaskId} in Google Tasks", taskListId, taskId);
                return Results.Json(new { error = "google tasks update failed" }, statusCode: StatusCodes.Status502BadGateway);
            }
        });
    }

    private static IcsFeedResponse ToResponse(IcsFeed feed) => new(feed.Id, feed.Name, new Uri(feed.Url).Host);
}

internal record ToggleTaskRequest(bool Completed);
