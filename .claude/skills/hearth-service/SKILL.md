---
name: hearth-service
description: Add a new .NET backend service to Hearth (apps/services/<Service>) and wire it through Docker Compose, Caddy, the Vite dev proxy, CI image publishing, health checks and the docs. Use this skill whenever the user asks for a new backend service, API, or data source that no existing service covers — including when a new widget needs data no service provides yet — even if they don't mention the skill by name.
---

# Hearth Service Creator

Adds one ASP.NET Core (.NET 11) Minimal API service. Every service is small and single-domain, owns its own SQLite file (if it stores anything), and is reached same-origin through Caddy at `/<prefix>`.

Throughout: `<Service>` is the PascalCase project name (`Birds`), `<prefix>` the lowercase route/compose name (`birds`), `<port>` the next free port.

## Step 0: Explore first

1. Pick the closest existing service and read it end to end:
   - `apps/services/Quote/` — upstream API + FusionCache, no database, no secrets
   - `apps/services/Birds/` — upstream API with an API key, SQLite-backed L2 cache, home location
   - `apps/services/Tasks/` — database-backed CRUD store with its schema in `Migrations/`
2. Pick `<port>`: one above the highest port in `infra/docker-compose.yml` (`ASPNETCORE_HTTP_PORTS`) and `infra/docker-compose.override.yml` (its localhost mappings include non-.NET ones like the renderer and Dozzle) — check both files rather than trusting a range written down anywhere.
3. Confirm the domain logic belongs in the backend (third-party calls, caching, math) — it does by default; the frontend stays a thin renderer.

## Step 1: The project

```
apps/services/<Service>/
  <Service>.csproj
  Program.cs
  Extensions/ServiceCollectionExtensions.cs
  Extensions/WebApplicationExtensions.cs
  Records/…            # response records (PascalCase properties; JSON is snake_case)
  Migrations/0001_baseline.sql  # database-backed only: the schema, run by DbUp at startup
  .env.example          # only if it needs env vars
```

**`<Service>.csproj`** — `TargetFramework`/`Nullable`/`ImplicitUsings` and every package version come from `apps/services/Directory.Build.props` / `apps/services/Directory.Packages.props`; don't redeclare them or add `Version=`:
```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <AssemblyName><Service></AssemblyName>
  </PropertyGroup>
  <ItemGroup>
    <!-- database-backed only: -->
    <ProjectReference Include="..\Data.Abstractions\Data.Abstractions.csproj" />
    <ProjectReference Include="..\Data\Data.csproj" />
    <!-- always: -->
    <ProjectReference Include="..\ServiceDefaults\ServiceDefaults.csproj" />
  </ItemGroup>
  <ItemGroup>
    <!-- only if it reads a local .env when run outside Docker: -->
    <PackageReference Include="DotNetEnv" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="<Service>.Tests" />
  </ItemGroup>
  <ItemGroup>
    <!-- database-backed only: the schema scripts -->
    <EmbeddedResource Include="Migrations\*.sql" />
  </ItemGroup>
</Project>
```
Never add `Microsoft.Data.Sqlite` directly — SQLite stays inside `apps/services/Data`. A new package is a version-less `<PackageReference>` here plus a `<PackageVersion>` in `apps/services/Directory.Packages.props`.

**`Program.cs`** — the health probe must be the first line:
```csharp
using ServiceDefaults;
using <Service>.Extensions;
using DotNetEnv; // only with DotNetEnv

// Docker's health check runs this binary with --health (see HealthProbe)
HealthProbe.ExitIfProbe(args);

Env.Load(); // only with DotNetEnv

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddServicesFor<Service>();
var app = builder.Build();
app.InitializeWebAppFor<Service>();
app.Run();

public partial class Program; // lets endpoint tests use WebApplicationFactory<Program>
```

**`ServiceCollectionExtensions.cs`** — every service calls `AddHearthWebDefaults()` (snake_case JSON; no CORS — everything is same-origin via Caddy) and registers health checks:
```csharp
public static void AddServicesFor<Service>(this IServiceCollection services)
{
    services.AddSqliteDatabase("<prefix>", "<prefix>.db"); // reads DB_PATH; never AddKeyedSingleton<IDatabase> yourself
    services.AddSqliteDistributedCache("<prefix>");        // restart-surviving L2 for upstream caches
    services.AddHearthCache();                             // FusionCache
    services.AddHttpClient<<Service>Fetcher>();
    services.AddHearthHomeLocation();                      // if it needs the household's location/time zone

    services.AddHearthWebDefaults();
    services.AddHealthChecks()
        .AddDatabase("<prefix>")
        .AddRequiredConfig("MY_API_KEY")
        .AddHomeLocation();
}
```
Drop the lines it doesn't need. A service with no database or config still gets `AddHearthWebDefaults()`; `MapHearthHealth` works without extra checks.

**`WebApplicationExtensions.cs`** — endpoints plus the health route:
```csharp
public static void InitializeWebAppFor<Service>(this WebApplication app)
{
    app.Add<Service>Endpoints();
    app.MapHearthHealth("<prefix>"); // GET /<prefix>/health — Settings → Diagnostics and Docker read it
}
```

### Backend rules

The full list is in [`apps/services/CLAUDE.md`](../../../apps/services/CLAUDE.md), which loads when you work under `apps/services/` — follow it over anything here. The ones a new service meets first:

- **Stores** take `IDatabase` via `[FromKeyedServices("<prefix>")]` — never the concrete `Database` or SQLite types. The schema lives in `Migrations/NNNN_<what>.sql` (plain SQL, `0001_baseline.sql` first); run it at startup with `app.Services.MigrateSqliteDatabase("<prefix>", typeof(<Store>).Assembly)` (see `apps/services/Tasks/Extensions/WebApplicationExtensions.cs`). A schema change is a new script, never an edit to one that has run.
- **Upstream caching:** `IFusionCache.GetOrSetAsync` with fail-safe on and the `HearthCache` timings, as `apps/services/CLAUDE.md` → Behaviour spells out — no hand-written cache tables or staleness checks. Key caches by the coordinates when location-dependent. Return 502 only when the call throws (nothing cached at all); 503 is for missing config (below). See `apps/services/Birds/Extensions/WebApplicationExtensions.cs`.
- **Required env vars:** `config.RequireOrFail(app.Logger, …, "MY_API_KEY")` in the endpoint — it logs a `LogError` and returns the 503 when one is missing.
- **Location/time zone:** read through `HomeLocationClient`, never `LATITUDE`/`LONGITUDE`/`TZ` directly (it falls back to them).
- **Numbers and URLs:** `config.GetValue<double>(…)` (invariant culture), never `double.Parse(config[…])`; build URLs with `string.Create(CultureInfo.InvariantCulture, …)`.
- **Records:** PascalCase properties; the snake_case JSON comes from `AddHearthWebDefaults()`.
- **OAuth sign-in:** keep the CSRF `state` in a `ServiceDefaults.OAuthStateStore` (`Issue()` on `/auth`, `TryConsume(state)` on `/callback`) — never a hand-rolled dictionary, which grows with every unauthenticated `/auth` hit. See `apps/services/Spotify/Extensions/WebApplicationExtensions.cs`.

## Step 2: Environment variables (if any)

1. `apps/services/<Service>/.env.example` — every var, commented, with where to get keys. The real `apps/services/<Service>/.env` is gitignored and optional — Compose loads it with `required: false` (below), so a fresh clone starts without it.
2. README → Configuration: a `**<Service>** (\`apps/services/<Service>/.env\`)` block.

## Step 3: Wire it up

| File | Add |
|------|-----|
| `Hearth.slnx` | `<Project Path="apps/services/<Service>/<Service>.csproj" />` in the `/services/` folder |
| `infra/docker-compose.yml` | A service block (below), plus `<prefix>-data:` under `volumes:` if it has a database, and `<prefix>` in **both** `frontend.depends_on` and `caddy.depends_on` (`condition: service_started`) — the two lists must name the same services |
| `infra/docker-compose.override.yml` | `<prefix>: ports: ["127.0.0.1:<port>:<port>"]`, and `<PREFIX>_URL=http://<prefix>:<port>` under `frontend.environment` |
| `infra/Caddyfile` | `handle /<prefix>* { reverse_proxy <prefix>:<port> }` alongside the others |
| `apps/frontend/vite.config.ts` | `'/<prefix>': process.env.<PREFIX>_URL ?? 'http://localhost:<port>'` in the dev proxy |
| `apps/frontend/src/lib/constants/services.ts` | `{ id: '<prefix>', label: '…' }` so Settings → Diagnostics lists it |
| `.github/workflows/ci.yml` | `- { service: <prefix>, project: <Service> }` in the `publish-images` matrix |
| `.claude/skills/hearth-verify/sandbox.override.yml` | `<prefix>: { ports: !reset [] }` — without it every sandbox binds `<port>` on the host and clashes with the live stack |
| `.claude/skills/hearth-verify/SKILL.md` | The live stack's port range in **Sandbox stack** and the `frontend` preview note, if `<port>` extends it |

There are no per-service Dockerfiles — `apps/services/Dockerfile` builds every service from the `SERVICE` build arg.

```yaml
    <prefix>:
        <<: *defaults
        image: ${HEARTH_IMAGE_PREFIX:-hearth}-<prefix>:${HEARTH_TAG:-latest}
        healthcheck:
            <<: *probe
            test: ["CMD", "/app/service", "--health", "/<prefix>/health"]
        build:
            context: ../apps/services
            args:
                SERVICE: <Service>
        env_file:                       # only with env vars
            - path: ../apps/services/<Service>/.env
              required: false           # a fresh clone has no .env yet
        environment:
            - DB_PATH=/data/<prefix>.db # only with a database
            - ASPNETCORE_HTTP_PORTS=<port>
            - DISPLAY_URL=http://display:8090 # only with AddHearthHomeLocation
        volumes:
            - <prefix>-data:/data       # only with a database
```

## Step 4: Frontend access

Add `apps/frontend/src/lib/api/<prefix>.ts` with the response interfaces and an exported `<prefix>` namespace (relative paths, the `get<T>`/`post<T>` helpers from `api/http.ts`), then add it to `api` and an `export type *` line in `apps/frontend/src/lib/api.ts`. The widget, store and polling are the `hearth-widget` skill's job.

## Step 5: Tests

Use the `write-unit-tests` skill: `tests/<Service>.Tests/`, added to `Hearth.slnx`. Cover the fetcher's mapping and failure paths, the store against `TempDatabase`, and at least `GET /<prefix>/health` with `WebApplicationFactory<Program>`.

## Step 6: Docs

- `docs/SOFTWARE-DESIGN.md` — a row in the Backend Services table (service, port, status, responsibility) and a `## <Service> Service` section (endpoints, env vars, caching, frontend integration), matching the others
- `README.md` — the service count and list in the "How it works" diagram, and the Configuration block
- `site/` — the host's service list (the diagram in `site/index.html`) and the status table in `site/build.html`
- `docs/PRODUCT.md` — if it changes product scope

## Checklist

- [ ] Read a similar service end to end; picked a free port
- [ ] csproj inherits shared props; no `Microsoft.Data.Sqlite`; `ServiceDefaults` referenced
- [ ] `HealthProbe.ExitIfProbe(args)` first in `Program.cs`; `public partial class Program;` at the end
- [ ] `AddHearthWebDefaults()`, health checks, `MapHearthHealth("<prefix>")`
- [ ] Stores use `[FromKeyedServices]` `IDatabase`; upstream calls cached with fail-safe FusionCache
- [ ] Missing env vars → `RequireOrFail` (logs `LogError`, returns 503); `.env.example` + README Configuration
- [ ] `Hearth.slnx`, `infra/docker-compose.yml` (+ volume, + `frontend` and `caddy` `depends_on`, `env_file` with `required: false`), override (port + frontend env), `infra/Caddyfile`, `vite.config.ts`, `services.ts`, CI `publish-images` matrix, `verify/sandbox.override.yml` (+ port range in `verify/SKILL.md`)
- [ ] `api/<prefix>.ts` namespace, wired into `api.ts`
- [ ] Test project added; `dotnet build Hearth.slnx && dotnet test Hearth.slnx` pass
- [ ] `docs/SOFTWARE-DESIGN.md`, `README.md`, `site/` updated
- [ ] In a `hearth-verify` sandbox stack (never a plain `docker compose up` — that replaces the live `hearth` project), `curl http://localhost:8880/<prefix>/health` is healthy and Settings → Diagnostics lists it
