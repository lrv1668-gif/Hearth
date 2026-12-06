using ServiceDefaults;
using DotNetEnv;
using Photos.Extensions;

// Docker's health check runs this binary with --health (see HealthProbe)
HealthProbe.ExitIfProbe(args);

Env.Load();

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 200L * 1024 * 1024);
// Uploads past 64 KB are buffered to ASPNETCORE_TEMP, which must exist (Compose points it at the
// /data volume: the root filesystem is read-only, and /tmp is a small RAM-backed tmpfs)
if (Environment.GetEnvironmentVariable("ASPNETCORE_TEMP") is { Length: > 0 } uploadTemp)
    Directory.CreateDirectory(uploadTemp);

builder.Services.AddServicesForPhotos();

var app = builder.Build();

app.InitializeWebAppForPhotos();

app.Run();
