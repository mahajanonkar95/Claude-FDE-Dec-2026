using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Extensions.Configuration;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.Local.json", optional: false)
    .Build();

string Setting(string key) =>
    config[key] is { Length: > 0 } value ? value : throw new InvalidOperationException($"Missing setting {key}");

var client = new AzureOpenAIClient(new Uri(Setting("AzureOpenAI:Endpoint")), new DefaultAzureCredential())
    .GetEmbeddingClient(Setting("AzureOpenAI:EmbeddingDeployment"));

string[] phrases = ["high blood pressure", "hypertension", "low blood pressure", "broken leg", "fractured femur"];

// One request for all five phrases.
var response = await client.GenerateEmbeddingsAsync(phrases);
var vectors = response.Value.Select(e => e.ToFloats().ToArray()).ToArray();

Console.WriteLine($"Vector length: {vectors[0].Length}");
Console.WriteLine();
Console.WriteLine($"{"",-22}" + string.Concat(phrases.Select(p => $"{p,22}")));
for (var i = 0; i < phrases.Length; i++)
{
    Console.Write($"{phrases[i],-22}");
    for (var j = 0; j < phrases.Length; j++)
        Console.Write($"{Cosine(vectors[i], vectors[j]),22:F2}");
    Console.WriteLine();
}

static double Cosine(float[] a, float[] b)
{
    double dot = 0, normA = 0, normB = 0;
    for (var i = 0; i < a.Length; i++)
    {
        dot += a[i] * b[i];
        normA += a[i] * a[i];
        normB += b[i] * b[i];
    }
    return dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
}
