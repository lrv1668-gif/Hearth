using Data.Extensions;
using ServiceDefaults;
using Sports.Records;

namespace Sports.Extensions;

public static class WebApplicationExtensions
{
    public static void InitializeWebAppForSports(this WebApplication app)
    {
        app.Services.MigrateSqliteDatabase("sports", typeof(FollowedTeamStore).Assembly);
        app.AddSportsEndpoints();
        app.MapHearthHealth("sports");
    }

    private static void AddSportsEndpoints(this WebApplication app)
    {
        app.MapGet("/sports/leagues", () => Leagues.All);

        app.MapGet("/sports/leagues/{league}/teams", async (string league, SportsService sports, CancellationToken ct) =>
        {
            if (Leagues.Find(league) is not { } found) return Results.NotFound();
            var (teams, error) = await Upstream.GetOr502Async(
                () => sports.TeamsAsync(found, ct), app.Logger, $"{found.Name} teams from ESPN", "teams fetch failed", ct);
            return error ?? Results.Ok(teams);
        });

        app.MapGet("/sports/followed", (FollowedTeamStore store) => store.List());

        // Saves the team's names and logo with it, so the list shows without asking ESPN
        app.MapPost("/sports/followed", async (FollowRequest req, FollowedTeamStore store, SportsService sports, CancellationToken ct) =>
        {
            if (Leagues.Find(req.League) is not { } league) return Results.BadRequest(new { error = "unknown league" });
            var (teams, error) = await Upstream.GetOr502Async(
                () => sports.TeamsAsync(league, ct), app.Logger, $"{league.Name} teams from ESPN", "teams fetch failed", ct);
            if (error is not null) return error;
            if (teams!.FirstOrDefault(t => t.Id == req.TeamId) is not { } team) return Results.NotFound();

            store.Follow(team);
            return Results.Ok(store.List());
        });

        app.MapDelete("/sports/followed/{league}/{teamId}", (string league, string teamId, FollowedTeamStore store) =>
        {
            store.Unfollow(league, teamId);
            return Results.NoContent();
        });

        app.MapGet("/sports/games", (FollowedTeamStore store, SportsService sports, CancellationToken ct) =>
            sports.BoardAsync(store.List(), ct));
    }
}
