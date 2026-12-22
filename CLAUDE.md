# CLAUDE.md

## Project
This is a training project for AI features in a US healthcare web app (synthetic data only). Languages: C# (.NET 8) for backend and tests, React for the web UI. Do not introduce any other language.

## Rules
- Never put keys, tokens or passwords in code or files. Authenticate with DefaultAzureCredential.
- Read all settings from configuration (appsettings*.json and environment variables), never hard-code them.
- Use only the synthetic data in the data/ folder. Never use real patient data.
- Do not log full prompts or patient-like text; log short previews and IDs.
- Use my own database schema and search index prefix from the settings file.
- Ask before running any command that deletes files or changes Azure resources.

## Commands
- Restore and build: `dotnet restore` then `dotnet build`
- Smoke test: `dotnet run --project tools/CheckEnv`
- Run the API (port 5080): `dotnet run --project src/Lab.Api`
- Run tests: `dotnet test`
- Start the React app (port 5173): `cd web`, `npm install`, `npm run dev`
