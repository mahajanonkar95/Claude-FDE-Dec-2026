using System.ClientModel;
using Azure.AI.OpenAI;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Pgvector;

const int BatchSize = 16;
const int MaxRetries = 5;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.Local.json", optional: false)
    .Build();

string Setting(string key) =>
    config[key] is { Length: > 0 } value ? value : throw new InvalidOperationException($"Missing setting {key}");

var credential = new DefaultAzureCredential();
var embeddings = new AzureOpenAIClient(new Uri(Setting("AzureOpenAI:Endpoint")), credential)
    .GetEmbeddingClient(Setting("AzureOpenAI:EmbeddingDeployment"));

// An Entra access token is used instead of a database password, and refreshed periodically.
var builder = new NpgsqlDataSourceBuilder(new NpgsqlConnectionStringBuilder
{
    Host = Setting("Postgres:Host"),
    Database = Setting("Postgres:Database"),
    Username = Setting("Postgres:User"),
    SslMode = SslMode.Require,
    MaxPoolSize = 5,
}.ConnectionString);
builder.UsePeriodicPasswordProvider(
    async (_, ct) => (await credential.GetTokenAsync(
        new TokenRequestContext(["https://ossrdbms-aad.database.windows.net/.default"]), ct)).Token,
    TimeSpan.FromMinutes(30),
    TimeSpan.FromSeconds(5));
builder.UseVector();
await using var db = builder.Build();

// No schema name: the login's default schema is used.
await using (var create = db.CreateCommand(
    "CREATE TABLE IF NOT EXISTS icd10_codes (code text PRIMARY KEY, description text NOT NULL, embedding vector(1536))"))
    await create.ExecuteNonQueryAsync();

var rows = ReadCsv(FindInRepo(Path.Combine("data", "icd10_sample.csv")));
Console.WriteLine($"Read {rows.Count} codes.");

var done = 0;
foreach (var batch in rows.Chunk(BatchSize))
{
    // The text that gets embedded is "<code>: <description>".
    var vectors = await EmbedWithRetry(batch.Select(r => $"{r.Code}: {r.Description}").ToArray());

    await using var upsert = db.CreateBatch();
    for (var i = 0; i < batch.Length; i++)
    {
        var command = new NpgsqlBatchCommand(
            "INSERT INTO icd10_codes (code, description, embedding) VALUES ($1, $2, $3) " +
            "ON CONFLICT (code) DO UPDATE SET description = EXCLUDED.description, embedding = EXCLUDED.embedding");
        command.Parameters.Add(new() { Value = batch[i].Code });
        command.Parameters.Add(new() { Value = batch[i].Description });
        command.Parameters.Add(new() { Value = new Vector(vectors[i]) });
        upsert.BatchCommands.Add(command);
    }
    await upsert.ExecuteNonQueryAsync();

    done += batch.Length;
    Console.WriteLine($"Saved {done}/{rows.Count}");
}

await using (var index = db.CreateCommand(
    "CREATE INDEX IF NOT EXISTS icd10_codes_embedding_hnsw ON icd10_codes USING hnsw (embedding vector_cosine_ops)"))
    await index.ExecuteNonQueryAsync();

await using var count = db.CreateCommand("SELECT count(*) FROM icd10_codes");
Console.WriteLine($"{await count.ExecuteScalarAsync()} rows in icd10_codes");

async Task<float[][]> EmbedWithRetry(string[] texts)
{
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            var response = await embeddings.GenerateEmbeddingsAsync(texts);
            return response.Value.Select(e => e.ToFloats().ToArray()).ToArray();
        }
        catch (ClientResultException e) when (e.Status == 429 && attempt <= MaxRetries)
        {
            var wait = TimeSpan.FromSeconds(10 * attempt);
            Console.WriteLine($"Rate limited (429). Retry {attempt}/{MaxRetries} in {wait.TotalSeconds}s.");
            await Task.Delay(wait);
        }
    }
}

static string FindInRepo(string relativePath)
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        var candidate = Path.Combine(dir.FullName, relativePath);
        if (File.Exists(candidate)) return candidate;
    }
    throw new FileNotFoundException($"Could not find {relativePath}");
}

// Header "code,description". A description may be quoted because it contains commas.
static List<(string Code, string Description)> ReadCsv(string path) =>
    File.ReadLines(path)
        .Skip(1)
        .Where(line => !string.IsNullOrWhiteSpace(line))
        .Select(line =>
        {
            var comma = line.IndexOf(',');
            var description = line[(comma + 1)..].Trim();
            if (description.Length > 1 && description[0] == '"' && description[^1] == '"')
                description = description[1..^1].Replace("\"\"", "\"");
            return (line[..comma].Trim(), description);
        })
        .ToList();
