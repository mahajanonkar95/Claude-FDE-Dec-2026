using Azure.AI.OpenAI;
using Azure.Core;
using Azure.Identity;
using Lab.Checks;
using Npgsql;
using Pgvector;

const string ViteCors = "vite-dev";
const int MaxQueryLength = 300;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);
// Added again so environment variables still override the local file.
builder.Configuration.AddEnvironmentVariables();

string Setting(string key) =>
    builder.Configuration[key] is { Length: > 0 } value ? value : throw new InvalidOperationException($"Missing setting {key}");

builder.Services.AddSingleton<TokenCredential>(new DefaultAzureCredential());
builder.Services.AddSingleton<HealthChecks>();
builder.Services.AddSingleton(sp => new AzureOpenAIClient(
    new Uri(Setting("AzureOpenAI:Endpoint")), sp.GetRequiredService<TokenCredential>()));
builder.Services.AddSingleton(sp =>
{
    var credential = sp.GetRequiredService<TokenCredential>();
    var source = new NpgsqlDataSourceBuilder(new NpgsqlConnectionStringBuilder
    {
        Host = Setting("Postgres:Host"),
        Database = Setting("Postgres:Database"),
        Username = Setting("Postgres:User"),
        SslMode = SslMode.Require,
        MaxPoolSize = 5,
    }.ConnectionString);
    // An Entra access token is used instead of a database password, and refreshed periodically.
    source.UsePeriodicPasswordProvider(
        async (_, ct) => (await credential.GetTokenAsync(
            new TokenRequestContext(["https://ossrdbms-aad.database.windows.net/.default"]), ct)).Token,
        TimeSpan.FromMinutes(30),
        TimeSpan.FromSeconds(5));
    source.UseVector();
    return source.Build();
});
builder.Services.AddCors(o => o.AddPolicy(ViteCors,
    p => p.WithOrigins("http://localhost:5173").WithMethods("GET")));

var app = builder.Build();

// Cross-origin calls are allowed only from the Vite dev server, only in Development.
if (app.Environment.IsDevelopment()) app.UseCors(ViteCors);

app.MapGet("/", () => "Lab.Api is running. Endpoints are added lab by lab.");

app.MapGet("/api/health", (HealthChecks checks, CancellationToken ct) => checks.RunAllAsync(ct));

app.MapGet("/api/search", async (
    string? q, int? k, AzureOpenAIClient openAi, NpgsqlDataSource db, ILogger<Program> logger, CancellationToken ct) =>
{
    var limit = k ?? 5;
    if (string.IsNullOrWhiteSpace(q) || q.Length > MaxQueryLength)
        return Results.BadRequest(new { error = $"q is required and must be at most {MaxQueryLength} characters." });
    if (limit is < 1 or > 20)
        return Results.BadRequest(new { error = "k must be between 1 and 20." });

    var embedding = await openAi.GetEmbeddingClient(Setting("AzureOpenAI:EmbeddingDeployment"))
        .GenerateEmbeddingAsync(q, cancellationToken: ct);

    await using var command = db.CreateCommand(
        "SELECT code, description, 1 - (embedding <=> @q) AS score FROM icd10_codes " +
        "ORDER BY embedding <=> @q LIMIT @k");
    command.Parameters.AddWithValue("q", new Vector(embedding.Value.ToFloats()));
    command.Parameters.AddWithValue("k", limit);

    var results = new List<SearchResult>();
    await using (var reader = await command.ExecuteReaderAsync(ct))
        while (await reader.ReadAsync(ct))
            results.Add(new SearchResult(reader.GetString(0), reader.GetString(1), reader.GetDouble(2)));

    // The query text is never logged: it could be patient-like text.
    logger.LogInformation("Search: query length {Length}, {Count} results", q.Length, results.Count);
    return Results.Ok(results);
});

app.Run();

record SearchResult(string Code, string Description, double Score);
