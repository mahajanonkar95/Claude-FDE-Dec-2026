using Azure.AI.OpenAI;
using Azure.Core;
using Azure.Search.Documents.Indexes;
using Microsoft.Extensions.Configuration;
using Npgsql;
using OpenAI.Chat;

namespace Lab.Checks;

public record CheckResult(string Name, bool Ok, string Detail);

/// <summary>The four connectivity checks, shared by tools/CheckEnv and the API.</summary>
public class HealthChecks(IConfiguration config, TokenCredential credential)
{
    public static IReadOnlyList<string> Names { get; } = ["chat", "embeddings", "postgres", "search"];

    public async Task<IReadOnlyList<CheckResult>> RunAllAsync(CancellationToken ct = default)
    {
        var results = new List<CheckResult>();
        foreach (var name in Names) results.Add(await RunOneAsync(name, ct));
        return results;
    }

    public Task<CheckResult> RunOneAsync(string name, CancellationToken ct = default) => name switch
    {
        "chat" => RunAsync(name, () => ChatAsync(ct)),
        "embeddings" => RunAsync(name, () => EmbeddingsAsync(ct)),
        "postgres" => RunAsync(name, () => PostgresAsync(ct)),
        "search" => RunAsync(name, () => SearchAsync(ct)),
        _ => throw new ArgumentException($"Unknown check '{name}'", nameof(name)),
    };

    private static async Task<CheckResult> RunAsync(string name, Func<Task<string>> check)
    {
        try
        {
            return new CheckResult(name, true, await check());
        }
        catch (Exception e)
        {
            // The innermost exception names the real cause (network, sign-in, role).
            var reason = e.GetBaseException().Message.Split('\n')[0].Trim();
            if (e is Azure.RequestFailedException { Status: > 0 } http) reason = $"{http.Status} {reason}";
            return new CheckResult(name, false, reason[..Math.Min(200, reason.Length)]);
        }
    }

    private string Setting(string key) =>
        config[key] is { Length: > 0 } value ? value : throw new InvalidOperationException($"Missing setting {key}");

    private AzureOpenAIClient OpenAi() => new(new Uri(Setting("AzureOpenAI:Endpoint")), credential);

    private async Task<string> ChatAsync(CancellationToken ct)
    {
        var chat = OpenAi().GetChatClient(Setting("AzureOpenAI:ChatDeployment"));
        ChatCompletion reply = await chat.CompleteChatAsync(
            [new UserChatMessage("Reply with one word: ready")], cancellationToken: ct);
        if (string.IsNullOrWhiteSpace(reply.Content.FirstOrDefault()?.Text))
            throw new InvalidOperationException("Empty reply");
        return "";
    }

    private async Task<string> EmbeddingsAsync(CancellationToken ct)
    {
        var client = OpenAi().GetEmbeddingClient(Setting("AzureOpenAI:EmbeddingDeployment"));
        var embedding = await client.GenerateEmbeddingAsync("chest pain", cancellationToken: ct);
        return $"vector length {embedding.Value.ToFloats().Length}";
    }

    private async Task<string> PostgresAsync(CancellationToken ct)
    {
        // An Entra access token is used as the password.
        var token = await credential.GetTokenAsync(
            new TokenRequestContext(["https://ossrdbms-aad.database.windows.net/.default"]), ct);
        var connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = Setting("Postgres:Host"),
            Database = Setting("Postgres:Database"),
            Username = Setting("Postgres:User"),
            Password = token.Token,
            SslMode = SslMode.Require
        }.ConnectionString;

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);

        await using (var ping = new NpgsqlCommand("SELECT 1", connection))
            await ping.ExecuteScalarAsync(ct);

        await using var command = new NpgsqlCommand("SELECT extname FROM pg_extension WHERE extname = 'vector'", connection);
        if (await command.ExecuteScalarAsync(ct) is null)
            throw new InvalidOperationException("vector extension missing");
        return "pgvector installed";
    }

    private async Task<string> SearchAsync(CancellationToken ct)
    {
        var client = new SearchIndexClient(new Uri(Setting("Search:Endpoint")), credential);
        var count = 0;
        await foreach (var _ in client.GetIndexNamesAsync(ct)) count++;
        return $"{count} indexes";
    }
}
