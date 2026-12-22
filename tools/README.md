# tools/

Console projects that **you create with Claude Code** during the labs. This folder is intentionally empty at the start.
Each tool reads `appsettings.Local.json` and signs in with `az login` (`DefaultAzureCredential`). No keys.

Later: `tools/EvalHarness` (Lab 8) scores the whole system and writes `out/eval/results.json`.
