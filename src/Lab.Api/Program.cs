using Azure.Core;
using Azure.Identity;
using Lab.Checks;

const string ViteCors = "vite-dev";

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);
// Added again so environment variables still override the local file.
builder.Configuration.AddEnvironmentVariables();

builder.Services.AddSingleton<TokenCredential>(new DefaultAzureCredential());
builder.Services.AddSingleton<HealthChecks>();
builder.Services.AddCors(o => o.AddPolicy(ViteCors,
    p => p.WithOrigins("http://localhost:5173").WithMethods("GET")));

var app = builder.Build();

// Cross-origin calls are allowed only from the Vite dev server, only in Development.
if (app.Environment.IsDevelopment()) app.UseCors(ViteCors);

app.MapGet("/", () => "Lab.Api is running. Endpoints are added lab by lab.");

app.MapGet("/api/health", (HealthChecks checks, CancellationToken ct) => checks.RunAllAsync(ct));

app.Run();
