# Lab 0: Landing-Zone Tour and Claude Code Setup

| | |
|---|---|
| **Day / Duration** | Day 1 · 20 minutes |
| **Format** | Guided, hands-on. Work on your own, sitting next to your resource-group partners. |
| **You will use** | VS Code, Claude Code, .NET, Node.js, Azure CLI. (The Azure and Foundry portals are shown by your instructor.) |
| **Languages** | C# (.NET) for services and tests, React for the web page. Nothing else. |
| **You will produce** | A working VS Code workspace, a local settings file, a project `CLAUDE.md`, and a smoke test that proves you can reach every service used in Labs 1–8 |

---

## 1. Why this lab exists

Every lab in this course runs against the same set of services, set up the way a production healthcare application would be set up. Before we build anything, you need to know three things:

1. **What is in your environment** and what each piece is for.
2. **How your code signs in** to those services (with your identity, not with passwords or keys pasted into code).
3. **How to work with Claude Code** inside this project so that it understands the project and its rules.

> **Good news:** you do **not** create anything in the Azure portal or in Azure AI Foundry, and you do **not** need to sign in to either of them. Everything is already set up for you. Your instructor will give you a short **guided tour** of the portals on screen, and then you do all of your real work in **VS Code**.

### Architecture at a glance

![Lab 0 architecture: your laptop signs in through Microsoft Entra ID and calls the Azure services using a token](docs/diagrams/lab-0-architecture.svg)

Read it left to right: your laptop signs in (1), gets a short-lived token (2), and your code calls the services with that token (3). Roles decide what you may call. Nothing in the picture needs a key.

## 2. Learning objectives

By the end of this lab you can:

- Name the purpose of each resource in the landing zone (from the instructor's tour).
- Know where your model deployments live and what their names are (from the tour and your values sheet).
- Sign in from your machine with `az login` and explain why no API keys are needed.
- Open the lab solution in VS Code, restore it, and fill in a local settings file.
- Start Claude Code, ask it to explain the project, and create a project `CLAUDE.md`.
- Run a C# smoke test that checks the chat model, embeddings, database and search service.

## 3. Before you start

You need the following. If any item is missing, tell the instructor now.

- [ ] Your **lab values sheet** (given by the instructor). It looks like the table in section 4.
- [ ] Your **lab sign-in** (an email address and password). You use it for `az login` in Part 4.
- [ ] **VS Code** with the **C# Dev Kit** and **Claude Code** extensions (Claude Code is already licensed for your team).
- [ ] **.NET SDK 8.0** (or the version your instructor names), **Node.js 20 LTS**, **Git**, and the **Azure CLI** (`az`).
- [ ] The **lab repository** cloned on your machine. In a terminal, go to the folder where you keep projects (for example `C:\work` or `~/work`) and run:

  ```bash
  git clone https://github.com/rohit-tiwari-leo/Claude-FDE-Dec-2026.git
  ```

  This creates a folder named **`Claude-FDE-Dec-2026`**. That folder is your project.

To check the tools, open a terminal (Windows: *Start → Terminal*; macOS: *Terminal*) and run:

```bash
dotnet --version
node --version
git --version
az --version
```

Each command should print a version number. For .NET you need `8.0` or higher, and for Node `20` or higher.

## 4. Your lab values

Write the values from your sheet here (or keep the sheet open). You will use them in Part 4.

| Item | Your value |
|---|---|
| Lab sign-in (email) | |
| Your team number | `__` (01 to 15) |
| Your team resource group (your Foundry account lives here) | `Claude-FDE-RG-__` |
| Shared resource group (database, search, speech, monitoring) | `Claude-FDE-RG-Shared` |
| Your participant sign-in | `User-__-Claude-FDE@rohittiwarileogmail.onmicrosoft.com` |
| Foundry project name | `fde-__-project` |
| Azure AI Foundry endpoint | `https://________.openai.azure.com/` |
| Chat model deployment name | |
| Embeddings model deployment name | |
| Speech service region | |
| PostgreSQL server host name | |
| PostgreSQL database name | |
| **Your** PostgreSQL schema name | |
| Azure AI Search endpoint | `https://________.search.windows.net` |
| **Your** search index prefix | |
| Application Insights name | |

> **Sharing:** three people share one team resource group, and everyone shares the database, search and speech services. To keep your work separate, each person has their own **database schema** and each team has its own **search index prefix** (the two bold rows). Always use **your** values for those, never someone else's.

> **Tip:** Values in `<angle brackets>` in this guide mean "replace with your own value". Do not type the brackets.

---

## Parts 1–3: Landing-zone tour (instructor-led, about 8 minutes)

**Watch the screen.** Your instructor will show the Azure portal and the Azure AI Foundry portal. You do **not** need to sign in to either, and you do not need to click along. Use the notes below to follow, and write down the answers to the questions in your own words.

### What the instructor will show

| # | What you will see | Where it lives | Question to answer |
|---|---|---|---|
| 1 | **Two resource groups:** your team group (`Claude-FDE-RG-<team>`) and `Claude-FDE-RG-Shared` | Azure portal → Resource groups | Why are some services shared and some per team? |
| 2 | **Foundry account and project** | Your team group | Where do the chat and embeddings models live? |
| 3 | **Model deployments** named `chat` and `embeddings` | Foundry portal → Models + endpoints | What is a *deployment name*, and why does your code use it? |
| 4 | **PostgreSQL flexible server** with the `VECTOR` extension allowed | Shared group | What is stored here, and what is a *schema* (yours is `uNN`)? |
| 5 | **Azure AI Search** and its (empty) indexes | Shared group | How is Search different from pgvector? When would you use each? |
| 6 | **Azure AI Speech** | Shared group | Which day and lab uses it? |
| 7 | **Application Insights, Log Analytics, Key Vault** | Shared group | Which day uses monitoring? Why is there a Key Vault if we use no keys? |
| 8 | **Access control (IAM):** the `FDE-Team-<team>` group and the *Cognitive Services OpenAI User* role | Team group and Foundry account | How can your code call the models with **no API key**? |
| 9 | The **location** of the Foundry account | Foundry account → Overview | Why is the region a **US** region for healthcare data? |

> **The big idea:** your code signs in **as you** and uses the roles in row 8. There are **no keys** to copy and none will appear in your code. This is how production systems avoid leaking secrets.

### Your notes (fill in during the tour)

1. In one sentence, what is each of these for: Foundry, PostgreSQL, Search, Speech?
2. Which resources are **per team** and which are **shared**?
3. Which resources can store vectors for semantic search? (Two answers.)
4. Why do we use deployment names like `chat` and `embeddings` in code?

> **Checkpoint:** you can answer questions 3 and 4 out loud. You have your **values sheet** with your own schema, index prefix and endpoint.

> **Optional self-tour (only if you are curious and your instructor says it is fine):** sign in at the Azure portal with your lab sign-in and look at the resources in your team group, read-only. Do not change anything. If you are asked for extra verification and it does not work, skip it. Nothing later depends on it.

---

## Part 4: Set up VS Code (4 minutes)

### 4.1 Open the solution

1. Open **VS Code**.
2. Choose **File → Open Folder…**, select the folder **`Claude-FDE-Dec-2026`** (the one that directly contains `Lab.sln`, `src` and `tools`), and click **Select Folder**.
   > **Common mistake:** if you open the parent folder, or a folder inside it, you will not see `tools/CheckEnv` where this guide says. Close the folder and open the right one.
3. If VS Code asks *"Do you trust the authors of the files in this folder?"*, click **Yes, I trust the authors**.
4. In the left **Explorer** panel, expand the folders. You should see something like:

```
Claude-FDE-Dec-2026/
├── Lab.sln
├── README.md
├── src/
│   └── Lab.Api/            ← ASP.NET Core API (C#)
├── tools/
│   └── CheckEnv/           ← THE SMOKE TEST FOLDER (see below)
├── tests/
├── web/                    ← React app
├── data/                   ← synthetic data only
└── prompts/
```

> **Where is the smoke test?** It lives in **`tools/CheckEnv`**. The folder is called *CheckEnv*, not "smoke". It already exists, but only holds two files: `README.md` and `appsettings.Local.example.json`. In **Part 6** Claude Code adds the program (`Program.cs`) next to them. Nothing is missing.
>
> **Can't see `tools/CheckEnv`?** (1) You opened the wrong folder (see above). (2) Your copy is old: run `git pull` in the terminal. (3) Click the small arrow next to `tools` in the Explorer panel to expand it.

### 4.2 Open the terminal inside VS Code

1. Choose **Terminal → New Terminal** (or press **Ctrl + `**).
2. A terminal opens at the bottom, already inside your project folder.

### 4.3 Sign in with Azure CLI

Your code will reuse this sign-in. Run:

```bash
az login
```

1. A browser window opens. Pick your **lab sign-in** and finish signing in.
2. Return to VS Code. The terminal prints a list of subscriptions.
3. Check that the right subscription is selected:

```bash
az account show --query "{name:name, user:user.name}" -o table
```

You should see the lab subscription and your lab email. If it shows a different subscription, run `az account set --subscription "<subscription name from your sheet>"`.

> **Sign-in prompts:** if Azure asks for extra verification (MFA) or a pass code, follow the instructor's instructions for your lab sign-in. If `az login` says **no subscriptions found**, tell the instructor. Do not try other accounts.

### 4.4 Restore the solution

```bash
dotnet restore
dotnet build
```

- `dotnet restore` downloads the NuGet packages. It may take 1–2 minutes.
- `dotnet build` should end with **Build succeeded** and `0 Error(s)`.
- If VS Code shows a pop-up about "required assets to build and debug", click **Yes**.

### 4.5 Create your local settings file

This file holds **settings** (names and addresses). It holds **no secrets**.

1. In the terminal (it must be open in the project folder), copy the template **twice**. One copy is for the smoke test in `tools/CheckEnv`, the other is for the API in `src/Lab.Api`, which you use from Lab 1 onwards:

   **Windows:**
   ```
   copy tools\CheckEnv\appsettings.Local.example.json tools\CheckEnv\appsettings.Local.json
   copy src\Lab.Api\appsettings.Local.example.json src\Lab.Api\appsettings.Local.json
   ```
   **macOS / Linux:**
   ```
   cp tools/CheckEnv/appsettings.Local.example.json tools/CheckEnv/appsettings.Local.json
   cp src/Lab.Api/appsettings.Local.example.json src/Lab.Api/appsettings.Local.json
   ```

2. In the Explorer panel, open **`tools/CheckEnv/appsettings.Local.json`**. (If your instructor sent you a ready-made `appsettings.Local.json` file, you can simply copy it over **both** files instead of typing the values.)
3. Replace each value using your lab values sheet:

```json
{
  "AzureOpenAI": {
    "Endpoint": "https://<your-foundry-endpoint>.openai.azure.com/",
    "ChatDeployment": "<chat deployment name>",
    "EmbeddingDeployment": "<embeddings deployment name>"
  },
  "Search": {
    "Endpoint": "https://<your-search-name>.search.windows.net",
    "IndexPrefix": "<your index prefix>"
  },
  "Postgres": {
    "Host": "<postgres server host name>",
    "Database": "<database name>",
    "User": "<your lab sign-in email>",
    "Schema": "<your schema name>"
  },
  "Speech": {
    "Region": "<speech region>"
  }
}
```

4. Save with **Ctrl + S** (macOS: **Cmd + S**).
5. Do the same for **`src/Lab.Api/appsettings.Local.json`**: paste the **same values** into it and save. (Two copies because the smoke test and the API are two separate programs. Both files are ignored by Git.)

> **Important rules**
> - Files named `appsettings.Local.json` are listed in `.gitignore`, so Git will not upload them. Never remove that rule.
> - Never paste keys, tokens or passwords into any file in this course. If you ever feel you need one, ask the instructor.

> **Checkpoint:** the settings file is saved, `dotnet build` succeeded, and `az account show` printed your lab email.

---

## Part 5: Meet Claude Code in this project (5 minutes)

You already know the basics of Claude Code. Now you will use it **inside this project**.

### 5.1 Start Claude Code

Choose either way.

- **Extension:** click the **Claude Code** icon at the top right of the editor toolbar (or open the Command Palette with **Ctrl + Shift + P** and run **Claude Code: Open**).
- **Terminal:** in the VS Code terminal, run:

```bash
claude
```

The first time, it may ask you to trust the folder. Choose **Yes**.

### 5.2 Ask it to explain the project (read-only)

Type this prompt exactly and press **Enter**:

```text
Explore this repository without changing anything. Give me:
1) a one-paragraph summary of what the project is for,
2) a list of the top-level folders and what each is for,
3) which settings in tools/CheckEnv/appsettings.Local.example.json are required,
4) anything that looks like it is missing.
```

What to expect:

- Claude Code will **ask permission** before it reads some files. Read each request, then choose **Allow** (or **Yes**).
- It answers in the panel. It should **not** edit any file for this prompt.

> **Beginner tip:** Claude Code shows you what it wants to do before it does it. For **reads** it is safe to allow. For **edits and commands**, read what it plans to change before you approve.

### 5.3 Create a project `CLAUDE.md`

`CLAUDE.md` is a file Claude Code reads **every time** it starts in this project. It holds the rules for your project, so you do not repeat them in every prompt.

Type this prompt:

```text
Create a file named CLAUDE.md in the project root. Keep it under 40 lines.
Include these sections:
## Project
One sentence: this is a training project for AI features in a US healthcare web app (synthetic data only). Languages: C# (.NET 8) for backend and tests, React for the web UI. Do not introduce any other language.
## Rules
- Never put keys, tokens or passwords in code or files. Authenticate with DefaultAzureCredential.
- Read all settings from configuration (appsettings*.json and environment variables), never hard-code them.
- Use only the synthetic data in the data/ folder. Never use real patient data.
- Do not log full prompts or patient-like text; log short previews and IDs.
- Use my own database schema and search index prefix from the settings file.
- Ask before running any command that deletes files or changes Azure resources.
## Commands
How to restore, build, run the API, run tests with dotnet test, and start the React app.
```

1. Claude Code shows the file it wants to create. Review it.
2. Choose **Allow / Yes** to create it.
3. Open **`CLAUDE.md`** in the Explorer panel and read it. Edit anything you disagree with and save.

> **Why this matters:** these rules are the same ones a production healthcare team would set. Notice that rule 1 matches what the instructor showed in the tour (no keys) and rule 4 is what Day 4 covers (PHI-safe logs).

---

## Part 6: Run the smoke test (the proof it all works) (a few minutes)

A **smoke test** is a tiny check that proves the main wires are connected before you build on them. You will have Claude Code write it, and then you will run it.

![Lab 0 smoke test: four checks and the output lines they produce](docs/diagrams/lab-0-smoke-test-flow.svg)

### 6.1 Ask Claude Code to write the test

```text
Create a .NET 8 console project in tools/CheckEnv (it may already contain only a settings
template) and add it to Lab.sln. Use top-level statements in Program.cs. Add NuGet packages:
Azure.Identity, Azure.AI.OpenAI, Npgsql, Azure.Search.Documents,
Microsoft.Extensions.Configuration.Json, Microsoft.Extensions.Configuration.EnvironmentVariables.
Read settings from appsettings.Local.json. Use DefaultAzureCredential everywhere (no API
keys). Print one line per check, either "PASS <name>" or "FAIL <name>: <short reason>".
Never print secrets or tokens. Checks:
1) Chat: call the chat deployment and ask for a one-word reply.
2) Embeddings: embed the text "chest pain" and print the vector length.
3) Postgres: connect with Npgsql using an Entra access token as the password, run SELECT 1,
   and confirm the "vector" extension is installed (SELECT extname FROM pg_extension).
4) Search: list index names from Azure AI Search.
Return a non-zero exit code if any check fails. Make sure appsettings.Local.json is copied
to the output folder and ignored by Git.
```

1. Review the plan Claude Code shows.
2. Approve the file creation. It may also ask to run `dotnet add package` and `dotnet build`. Read each command, then approve.
3. Open `tools/CheckEnv/Program.cs` and skim it. You do not need to understand every line, but find these three things:
   - `new DefaultAzureCredential()`: this is the "sign in as me" part.
   - Settings come from configuration, not typed into the file.
   - Nothing prints a token.

### 6.2 Run it

In the terminal:

```bash
dotnet run --project tools/CheckEnv
```

**Expected output (the numbers may differ):**

```text
PASS chat
PASS embeddings (vector length 1536)
PASS postgres (pgvector installed)
PASS search (0 indexes)
```

> The search service may list zero indexes now. You create the first one in Lab 1. That is still a **PASS**.

### 6.3 If a check fails, ask Claude Code to help

Copy the failing line and use this prompt:

```text
This line failed when I ran tools/CheckEnv:
<paste the FAIL line here>
Explain the likely cause in simple words, and suggest the smallest fix. Do not change
any file until I say so.
```

Common causes:

| Symptom | Likely cause | What to do |
|---|---|---|
| `FAIL chat: 401` or `CredentialUnavailable` | Not signed in, or the wrong account | Run `az login` again, then `az account show` |
| `FAIL chat: 404 DeploymentNotFound` | The deployment **name** is wrong in the settings file | Compare with the deployment names on your values sheet (`chat`, `embeddings`) |
| `FAIL chat: 403` | Your role does not allow model calls | Tell the instructor |
| `FAIL postgres: timeout` or could not connect | Wrong host name, or network rule | Check `Postgres:Host`; then tell the instructor |
| `FAIL postgres: password authentication failed` | `Postgres:User` is not your sign-in email | Fix `User` in the settings file |
| `FAIL search: 403` | Your role does not allow search reads | Tell the instructor |
| Build error `package not found` | NuGet packages not restored | Run `dotnet restore` |
| `Settings file not found` or a null value | File name or folder wrong, or a value missing | Check the file is named `appsettings.Local.json` and compare with the example file |

> **Checkpoint:** all four lines say **PASS**. If you are stuck for more than 3 minutes, raise your hand. Do not skip ahead; Lab 1 depends on this.

---

## Optional stretch: show it in a React page

Do this if you finish early. It connects the C# API to React, the same shape as your real application.

```text
In src/Lab.Api add a GET /api/health endpoint that runs the same four checks as
tools/CheckEnv and returns JSON like [{"name":"chat","ok":true,"detail":"..."}].
Share the check code in a small class library instead of copying it. Then, in web/, add a
React component HealthCard that calls /api/health and shows each check with a green or red
badge. Enable CORS for the Vite dev server only. Do not add any new language.
```

Run the API (`dotnet run --project src/Lab.Api`) in one terminal and the web app (`cd web`, `npm install`, `npm run dev`) in another. Open the address that Vite prints. You should see four green badges.

---

## QA track (for test engineers, or anyone who finishes early)

Test engineers can turn the smoke test into **repeatable automated tests** with xUnit. Use this prompt:

```text
Read tools/CheckEnv/Program.cs. Create tests/Lab.Smoke.Tests as an xUnit project (net8.0)
and add it to Lab.sln. Write one test per service (chat, embeddings, postgres, search).
Each test must fail with a clear message if the service is unreachable. Share the check
code with the console tool through a class library instead of copying it. Do not print secrets.
```

Then run:

```bash
dotnet test
```

You should see `Passed: 4`.

**Think about it:** which of these checks would you run (a) on every code change, (b) once a day, (c) before a release? Write your answer in one line in `CLAUDE.md` under a new heading `## Test strategy`. Day 4 builds on this idea.

---

## What you learned

- Your environment has **separate services** for models, vectors, relational data, speech and telemetry.
- Your code signs in **with your identity** (`az login` and `DefaultAzureCredential`), so **no keys** appear in code.
- Settings files hold **settings only**, and the local one is never committed.
- `CLAUDE.md` gives Claude Code the **rules of the project** once, for every session.
- A **smoke test** proves the connections before you build on them.

## Final checklist

- [ ] I found my resource group and named what each resource is for.
- [ ] I found my chat and embeddings deployment names in Azure AI Foundry.
- [ ] `az account show` shows my lab email.
- [ ] `dotnet build` succeeded.
- [ ] `appsettings.Local.json` is filled in with **my** schema and index prefix and is **not** tracked by Git (`git status` does not list it).
- [ ] `CLAUDE.md` exists in the project root.
- [ ] `dotnet run --project tools/CheckEnv` prints **PASS** for all four checks.

## Next

**Lab 1:** you will turn clinical text into embeddings, store them in PostgreSQL with pgvector, and build a `/search` API.

---

## Appendix A: Reference `Program.cs`

Use this only to **compare** with what Claude Code generated, or if the instructor tells you to. Your version may look different and still be correct.

```csharp
using Azure.AI.OpenAI;
using Azure.Core;
using Azure.Identity;
using Azure.Search.Documents.Indexes;
using Microsoft.Extensions.Configuration;
using Npgsql;
using OpenAI.Chat;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.Local.json", optional: false)
    .AddEnvironmentVariables()
    .Build();

var cred = new DefaultAzureCredential();
var failed = false;

void Report(bool ok, string name, string detail = "")
{
    if (!ok) failed = true;
    Console.WriteLine(ok
        ? $"PASS {name}" + (detail.Length > 0 ? $" ({detail})" : "")
        : $"FAIL {name}: {detail}");
}

static string Short(Exception e) => e.Message.Split('\n')[0][..Math.Min(120, e.Message.Split('\n')[0].Length)];

// 1) Chat
var aoai = new AzureOpenAIClient(new Uri(config["AzureOpenAI:Endpoint"]!), cred);
try
{
    ChatClient chat = aoai.GetChatClient(config["AzureOpenAI:ChatDeployment"]!);
    ChatCompletion r = await chat.CompleteChatAsync(
        new UserChatMessage("Reply with one word: ready"));
    Report(true, "chat", r.Content[0].Text.Trim());
}
catch (Exception e) { Report(false, "chat", Short(e)); }

// 2) Embeddings
try
{
    var emb = aoai.GetEmbeddingClient(config["AzureOpenAI:EmbeddingDeployment"]!);
    var e = await emb.GenerateEmbeddingAsync("chest pain");
    Report(true, "embeddings", $"vector length {e.Value.ToFloats().Length}");
}
catch (Exception e) { Report(false, "embeddings", Short(e)); }

// 3) Postgres (Entra token as the password)
try
{
    var token = await cred.GetTokenAsync(new TokenRequestContext(
        new[] { "https://ossrdbms-aad.database.windows.net/.default" }));
    var csb = new NpgsqlConnectionStringBuilder
    {
        Host = config["Postgres:Host"],
        Database = config["Postgres:Database"],
        Username = config["Postgres:User"],
        Password = token.Token,
        SslMode = SslMode.Require
    };
    await using var conn = new NpgsqlConnection(csb.ConnectionString);
    await conn.OpenAsync();
    await using var cmd = new NpgsqlCommand("SELECT extname FROM pg_extension", conn);
    var exts = new List<string>();
    await using (var rd = await cmd.ExecuteReaderAsync())
        while (await rd.ReadAsync()) exts.Add(rd.GetString(0));
    var hasVector = exts.Contains("vector");
    Report(hasVector, "postgres", hasVector ? "pgvector installed" : "vector extension missing");
}
catch (Exception e) { Report(false, "postgres", Short(e)); }

// 4) Search
try
{
    var idx = new SearchIndexClient(new Uri(config["Search:Endpoint"]!), cred);
    var count = 0;
    await foreach (var _ in idx.GetIndexNamesAsync()) count++;
    Report(true, "search", $"{count} indexes");
}
catch (Exception e) { Report(false, "search", Short(e)); }

return failed ? 1 : 0;
```

## Appendix B: Handy commands

| Task | Command |
|---|---|
| Who am I signed in as? | `az account show` |
| Sign in again | `az login` |
| Restore and build | `dotnet restore` then `dotnet build` |
| Run the smoke test | `dotnet run --project tools/CheckEnv` |
| Run the API | `dotnet run --project src/Lab.Api` |
| Run all tests | `dotnet test` |
| Start the React app | `cd web` then `npm install` then `npm run dev` |
| Start Claude Code in the terminal | `claude` |
| Clear the Claude Code conversation | `/clear` |
| Show Claude Code help | `/help` |
| Stop Claude Code mid-answer | `Esc` |
