using System.Net.Http.Json;
using System.Text.Json;
using Xunit.Abstractions;

namespace Lab.Search.Tests;

/// <summary>Live evaluation: Lab.Api must be running.</summary>
public class GoldenQueryTests(ITestOutputHelper output)
{
    private record GoldenQuery(string Query, string[] Expected);
    private record Hit(string Code, string Description, double Score);

    [Fact]
    public async Task Hit_at_3_is_at_least_80_percent()
    {
        var baseUrl = Environment.GetEnvironmentVariable("SEARCH_BASE_URL") ?? "http://localhost:5080";
        using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

        var golden = JsonSerializer.Deserialize<GoldenQuery[]>(
            File.ReadAllText(FindInRepo(Path.Combine("data", "golden_queries.json"))),
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        int at1 = 0, at3 = 0;
        var misses = new List<string>();
        foreach (var g in golden)
        {
            var hits = (await http.GetFromJsonAsync<Hit[]>($"/api/search?q={Uri.EscapeDataString(g.Query)}&k=3"))!;
            if (hits.Length > 0 && g.Expected.Contains(hits[0].Code)) at1++;
            if (hits.Any(h => g.Expected.Contains(h.Code))) at3++;
            else misses.Add($"\"{g.Query}\" expected {string.Join("/", g.Expected)}, got " +
                            string.Join(", ", hits.Select(h => $"{h.Code} ({h.Score:F2})")));
        }

        double rate1 = (double)at1 / golden.Length, rate3 = (double)at3 / golden.Length;
        output.WriteLine($"hit@1 = {rate1:F2} ({at1}/{golden.Length})");
        output.WriteLine($"hit@3 = {rate3:F2} ({at3}/{golden.Length})");
        output.WriteLine(misses.Count == 0 ? "No misses at k=3." : "Misses at k=3:\n" + string.Join("\n", misses));

        Assert.True(rate3 >= 0.80, $"hit@3 is {rate3:F2}, below 0.80");
    }

    private static string FindInRepo(string relativePath)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relativePath);
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException($"Could not find {relativePath}");
    }
}
