using Azure.Identity;
using Lab.Checks;
using Microsoft.Extensions.Configuration;

namespace Lab.Smoke.Tests;

/// <summary>Live tests: they call the real services, signed in as you (`az login`).</summary>
public class SmokeTests
{
    private static readonly HealthChecks Checks = new(
        new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            // Optional so that a CI run can supply settings as environment variables.
            .AddJsonFile("appsettings.Local.json", optional: true)
            .AddEnvironmentVariables()
            .Build(),
        new DefaultAzureCredential());

    [Fact]
    public Task Chat_deployment_replies() => AssertPasses("chat");

    [Fact]
    public Task Embeddings_deployment_returns_a_vector() => AssertPasses("embeddings");

    [Fact]
    public Task Postgres_is_reachable_and_has_pgvector() => AssertPasses("postgres");

    [Fact]
    public Task Search_service_lists_indexes() => AssertPasses("search");

    private static async Task AssertPasses(string name)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var result = await Checks.RunOneAsync(name, timeout.Token);
        Assert.True(result.Ok, $"The {name} check failed: {result.Detail}");
    }
}
