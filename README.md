# FDE Lab: Enterprise GenAI for US Healthcare

Training solution. All data in `data/` is **synthetic or public code-set data**. Never add real patient data. Start with [PREREQUISITES.md](PREREQUISITES.md).

| Folder | Purpose |
|---|---|
| `src/Lab.Api` | ASP.NET Core (.NET 8) API on port 5080. Endpoints are added lab by lab. |
| `tools/` | Console tools you create: `CheckEnv` (Lab 0), `EmbedDemo` and `Ingest` (Lab 1), `SearchIndexer` (Lab 2), `MakeAudio` and `Transcribe` (Lab 4), `EvalHarness` (Lab 8). |
| `tests/` | xUnit projects you create: `Lab.Search.Tests` (Lab 1), `Lab.Retrieval.Tests` (Lab 2), `Lab.Suggest.Tests` (Lab 3), `Lab.Soap.Tests` (Lab 4), `Lab.Uc1.Tests` (Lab 5), `Lab.Booking.Tests` (Lab 6), `Lab.Graph.Tests` (Lab 7) and `Lab.Eval.Tests` (Lab 8). |
| `web/` | React (Vite) app on port 5173. Proxies `/api` to the API. |
| `prompts/` | Versioned prompt files (`*.v1.txt`, `*.v2.txt`). Prompts are code. |
| `data/` | Codes, notes, queries, conversations and schemas. See `data/README.md`. |
| `out/` | Generated reports, audio and transcripts. **Git-ignored. Delete at the end of each day.** |

## Lab map

| Day | Lab | You build |
|---|---|---|
| 1 | Lab 0 | Environment, `az login`, Claude Code, smoke test |
| 1 | Lab 1 | Embeddings, pgvector, `/api/search`, golden-query score |
| 2 | Lab 2 | Keyword, hybrid (RRF) and Azure AI Search modes, comparison report |
| 2 | Lab 3 | `/api/suggest-codes` with Semantic Kernel, structured JSON, tests |
| 2 | Lab 4 | Text to speech, transcription, `/api/soap`, tests (UC1) |
| 3 | Lab 5 | UC1 mapping agent: workflow graph, checkpoints, clinician approval gate |
| 3 | Lab 6 | UC2 booking assistant: read tools, proposal, Confirm endpoint, 15 conversation tests |
| 3 | Lab 7 | Neo4j and Cypher: validate code combinations, findings with evidence |
| 4 | Lab 8 | Evaluation harness, thresholds, baseline, Promptfoo, CI gate |

## Orchestration diagrams

Two reference diagrams show how orchestration is built in this course (C#, Semantic Kernel and a hand-written graph runner):

- [Orchestrating one AI feature](docs/diagrams/orchestration-1-single-ai-feature.png): intake, retrieve, prompt, model call, verify in code, respond.
- [Orchestrating the whole application](docs/diagrams/orchestration-2-application-level.png): router, graph runner, policy, shared state and the AI capabilities (UC1, UC2, UC3, rule validator).

## Quick start
```bash
az login
dotnet restore && dotnet build
dotnet run --project src/Lab.Api          # http://localhost:5080
cd web && npm install && npm run dev      # http://localhost:5173
```
Settings go in `src/Lab.Api/appsettings.Local.json` (copy from the `.example.json` next to it). That file is git-ignored. No keys or passwords anywhere: sign in with `az login`.
