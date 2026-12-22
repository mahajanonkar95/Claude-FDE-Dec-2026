using Azure.Identity;
using Lab.Checks;
using Microsoft.Extensions.Configuration;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.Local.json", optional: false)
    .AddEnvironmentVariables()
    .Build();

// Signs in as you, reusing your `az login` session. No API keys.
var results = await new HealthChecks(config, new DefaultAzureCredential()).RunAllAsync();

foreach (var r in results)
    Console.WriteLine(r.Ok
        ? $"PASS {r.Name}" + (r.Detail.Length > 0 ? $" ({r.Detail})" : "")
        : $"FAIL {r.Name}: {r.Detail}");

return results.All(r => r.Ok) ? 0 : 1;
