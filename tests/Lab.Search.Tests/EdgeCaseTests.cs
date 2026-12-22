using System.Net;
using System.Net.Http.Json;
using Xunit.Abstractions;

namespace Lab.Search.Tests;

/// <summary>Live edge-case tests for /api/search: Lab.Api must be running.</summary>
public class EdgeCaseTests(ITestOutputHelper output)
{
    private record Hit(string Code, string Description, double Score);

    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri(Environment.GetEnvironmentVariable("SEARCH_BASE_URL") ?? "http://localhost:5080"),
    };

    private static Task<HttpResponseMessage> Search(string q, int k = 5) =>
        Http.GetAsync($"/api/search?q={Uri.EscapeDataString(q)}&k={k}");

    [Fact]
    public async Task Empty_query_is_rejected() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Search("")).StatusCode);

    [Fact]
    public async Task Query_over_300_characters_is_rejected() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Search(new string('a', 301))).StatusCode);

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public async Task K_outside_1_to_20_is_rejected(int k) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Search("cough", k)).StatusCode);

    [Theory]
    [InlineData("' ; --")]
    [InlineData("cough\"; DROP TABLE icd10_codes; --")]
    public async Task Quotes_and_sql_characters_are_treated_as_text(string q)
    {
        var response = await Search(q);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // The table is still there and still answers.
        var after = await Search("cough");
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.NotEmpty((await after.Content.ReadFromJsonAsync<Hit[]>())!);
    }

    [Fact]
    public async Task Nonsense_query_still_returns_results()
    {
        // Vector search ranks every stored row by distance to the query vector and returns the k nearest.
        // Any text, even nonsense, becomes a vector, so some rows are always "nearest". There is no
        // notion of "no match" unless we add a score threshold.
        var response = await Search("zzzzqqq");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var hits = (await response.Content.ReadFromJsonAsync<Hit[]>())!;
        Assert.NotEmpty(hits);
        output.WriteLine($"Top result for nonsense: {hits[0].Code} {hits[0].Description}, score {hits[0].Score:F2}");
    }
}
