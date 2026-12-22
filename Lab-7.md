# Lab 7: Neo4j, Cypher and invalid-combination checks

| | |
|---|---|
| **Day / Duration** | Day 3 · 25 minutes (Part 6 is stretch) |
| **Format** | Guided, hands-on. You add to the same API project as Labs 1 to 6. |
| **You will use** | VS Code, Claude Code, C# (.NET 8), **Neo4j** (shared server) and the **Cypher** query language, `Neo4j.Driver` (NuGet), xUnit |
| **You will produce** | (1) a small **practice graph** of your own, (2) Cypher for allowed modifiers, bundling and conflicts, (3) `POST /api/validate-claim` that returns **findings with a graph path as evidence**, (4) UC3 code suggestions checked against the graph, (5) tests that need **no model** |
| **Builds on** | Lab 3 (`/api/suggest-codes`) |

---

## 1. What you are building

Vector search finds things that **mean the same**. Some questions are about **how things connect**:

> "Can these two diagnosis codes be reported together?" "Is this modifier allowed with this procedure?" "Do these two procedures bundle when billed on the same day?"

Those are **relationships and rules**, so you store them as a **graph** and ask the graph.

```
UC3 suggestions (Lab 3)  ─┐
                           ├─► POST /api/validate-claim ─► Cypher (parameters) ─► Neo4j ─► findings + evidence path ─► human coder
claim lines (procedures) ─┘          code builds the lists, graph holds the rules
```

Four design ideas:

1. **Entities from search, relationships from the graph, rules from data.** The graph is **not** a replacement for Labs 1 to 3.
2. **Parameters, never string concatenation.** Cypher injection is real.
3. **Every finding carries evidence:** which relationship, which source, which version. That is the audit trail.
4. **The graph suggests nothing. It only checks.** A human decides.

> **Important:** this is a **teaching sample**, not payer or CMS policy. The diagnosis codes are ICD-10-CM (public). The procedure and modifier codes (`P-OV1`, `MOD-A`, …) are **invented placeholders**. CPT and HCPCS are AMA-copyrighted and not used in this course. In production the relationships come from **licensed, versioned sources** and carry provenance.

### Architecture at a glance

![Lab 7 architecture: graph model and validator](docs/diagrams/lab-7-architecture.svg)

## 2. Learning objectives

By the end you can:

- Explain **nodes, relationships and properties** and why relationship types read like sentences.
- Write Cypher `MATCH` patterns with **parameters** and read parentheses as nodes and square brackets as relationships.
- Detect **conflicts, missing companions, invalid modifiers and bundling** with queries.
- Return a **path as evidence** for each finding.
- Say honestly **when not to use a graph**.

## 3. Before you start (3 minutes)

- [ ] Lab 3 works (`POST /api/suggest-codes`).
- [ ] The instructor has told you the **Neo4j address** and the **password** (spoken or on the board, **not** in the repository).
- [ ] New files are present: `data/graph/` (`load.cypher`, `claims_sample.json`, `notes/g-01.txt`, `g-02.txt`, `README.md`). If not, run `git pull`.
- [ ] Claude Code is open in the project folder. Run `/clear`.

> **Rules for this lab**
> - **Never write the Neo4j password in any file** and never paste it into the Claude Code chat. Put it in an **environment variable** in the terminal where you start the API:
>   - Windows PowerShell: `$env:Neo4j__Password = "PASSWORD-FROM-INSTRUCTOR"`
>   - macOS / Linux: `export Neo4j__Password='PASSWORD-FROM-INSTRUCTOR'`
> - The server is **shared by 45 people** and the main graph is **read-only by agreement**. Your own experiments use only nodes labelled `Practice` with **your owner tag**.
> - Add this to your settings file (this is not a secret): `"Neo4j": { "Uri": "bolt://<address-from-instructor>:7687", "User": "neo4j" }`
> - Synthetic data only.

---

## Part 1: Connect and look around (3 minutes)

1. Open the Neo4j Browser at `http://<address-from-instructor>:7474`. Connect URL `bolt://<address>:7687`, user `neo4j`, the password from the instructor.
2. Run:

```cypher
MATCH (n) RETURN labels(n)[0] AS label, count(*) AS n ORDER BY n DESC
```

You should see `Diagnosis` (61), `Procedure` (4) and `Modifier` (3).

3. Run `MATCH (n:Procedure) RETURN n` and look at the picture. Click a node. Find its properties.

> **Checkpoint:** you can see the graph in the browser. If the connection fails, tell the instructor the exact error text.

---

## Part 2: Read Cypher, then write your own (6 minutes)

### 2.1 Your own tiny graph (so you can create and delete safely)

Set your tag once (use **your** user number):

```cypher
:param owner => 'u07'
```

Create a small graph:

```cypher
CREATE (a:Practice {owner: $owner, name: 'Aspirin'})-[:TREATS]->(b:Practice {owner: $owner, name: 'Headache'})
```

Read it:

```cypher
MATCH (a:Practice {owner: $owner})-[:TREATS]->(b:Practice {owner: $owner}) RETURN a.name, b.name
```

Delete **only yours**:

```cypher
MATCH (n:Practice {owner: $owner}) DETACH DELETE n
```

How to read a pattern: `( )` is a **node**, `[ ]` is a **relationship**, `->` is its **direction**, `{ }` filters properties, `$name` is a **parameter**.

> **Never run a `DELETE` without a `WHERE` or a property filter on the shared graph.** If someone breaks it, the instructor reloads it in 10 seconds.

### 2.2 The three questions

![Lab 7 teaching graph](docs/diagrams/lab-7-graph-model.svg)

Open `data/graph/load.cypher` and find the relationship types: `CONFLICTS_WITH`, `REQUIRES_ANY_OF`, `ALLOWS_MODIFIER`, `BUNDLES_WITH`, `SUPPORTED_BY`. Then run these in the browser (set the parameters first with `:param`):

```cypher
:param code => 'P-MIN'
MATCH (p:Procedure {code: $code})-[:ALLOWS_MODIFIER]->(m:Modifier)
RETURN m.code AS modifier, m.description AS meaning
```

```cypher
:param codes => ['E11.9', 'E11.65', 'I10']
MATCH (a:Diagnosis)-[r:CONFLICTS_WITH]-(b:Diagnosis)
WHERE a.code IN $codes AND b.code IN $codes AND a.code < b.code
RETURN a.code AS first, b.code AS second, r.basis AS why, r.source AS source, r.version AS version
```

```cypher
MATCH (a:Procedure {code: 'P-OV1'})-[r:BUNDLES_WITH]-(b:Procedure {code: 'P-MIN'})
RETURN a.code, b.code, r.modifierOn AS modifier_goes_on, r.unlessModifier AS unless_this_modifier
```

> **Think about it:** the second query uses `-[r:CONFLICTS_WITH]-` with **no arrow**. Why? (Answer: a conflict is mutual, and we stored each pair once.) What does `a.code < b.code` prevent? (Answer: the same pair appearing twice.)

> **Checkpoint:** the second query returns exactly one row (`E11.9` and `E11.65`).

---

## Part 3: The validator in C# (8 minutes)

```text
In src/Lab.Api add a folder Graph. Use the official NuGet package Neo4j.Driver (a version compatible with Neo4j 5).
Settings: Neo4j:Uri and Neo4j:User from configuration; the PASSWORD is read from configuration key Neo4j:Password,
which comes from the environment variable Neo4j__Password. Never write a password in any file and never log it.

1. ClaimValidator.Validate(dx codes, claim lines) -> list of findings. Use ONE driver for the whole app (singleton), READ sessions only,
   a 5-second query timeout, and PARAMETERS in every query (never build Cypher with string concatenation or interpolation).
   A claim line is { procedure, modifiers[] }.
2. Checks (each is one small Cypher query; list inputs are passed as parameters):
   - UNKNOWN_CODE (error): a diagnosis or procedure code that is not a node in the graph.
   - DX_CONFLICT (error): two diagnosis codes joined by CONFLICTS_WITH (undirected, each pair once).
   - MISSING_COMPANION (error): a diagnosis with REQUIRES_ANY_OF where none of the required codes is in the claim.
   - INVALID_MODIFIER (error): a modifier on a line that its procedure does not ALLOW_MODIFIER (also if the modifier is unknown).
   - BUNDLED_NO_MODIFIER (error): two procedures on the claim joined by BUNDLES_WITH, where the line for r.modifierOn does not carry r.unlessModifier.
   - UNSUPPORTED_PROCEDURE (warning): a procedure that is not supportedByAnyDiagnosis and has no SUPPORTED_BY edge to any diagnosis on the claim.
3. Every finding: { type, severity, codes[], message, evidence: { relationship, source, version, basis } } where evidence comes from
   the relationship properties in the graph (source, version, basis) so the finding can be audited. The message is fixed text per type; never include free text.
4. POST /api/validate-claim: body { "dx": ["I10"], "lines": [ { "procedure": "P-OV1", "modifiers": [] } ] }.
   400 if dx has more than 30 codes or a code is longer than 12 characters or contains anything but letters, digits, dot and dash. Return { findings: [...] }.
   If Neo4j is unreachable return 503 { "error": "graph_unavailable" }, never a stack trace.
Log only counts and timings. Build and show me the Cypher of each check.
```

Try it:

```bash
curl -s -X POST http://localhost:5080/api/validate-claim -H "Content-Type: application/json" \
  -d '{"dx":["E11.9","E11.65"],"lines":[]}'
```

You should see **one** `DX_CONFLICT` finding with `evidence.source`, `version` and `basis`. That is your **traceable path**.

> **Think about it:** the validator **never** adds a code and never "fixes" a claim. Why is a checker that only reports safer than one that corrects?

> **Checkpoint:** a valid claim returns `findings: []`, an invalid one returns a finding with evidence.

---

## Part 4: Combine with UC3 (4 minutes)

```text
Extend POST /api/suggest-codes: after the verified suggestions, call ClaimValidator with the suggested codes as dx and no lines,
and add "graphFindings" (list) and "graphAvailable" (bool) to the response. If Neo4j fails, return the normal response with
graphAvailable false and graphFindings empty. Do not change the suggestions themselves; findings are for the human coder.
```

Run the two demo notes:

```bash
curl -s -X POST http://localhost:5080/api/suggest-codes -H "Content-Type: text/plain" --data-binary @data/graph/notes/g-01.txt
curl -s -X POST http://localhost:5080/api/suggest-codes -H "Content-Type: text/plain" --data-binary @data/graph/notes/g-02.txt
```

`g-01` mentions **prediabetes (last year)** and **type 2 diabetes (today)**. `g-02` has a **copied-forward** "former smoker" line next to a current smoker. A model **may** suggest both codes of each pair. If it does, `graphFindings` shows the conflict. If it does not, the model was careful that time: say so, that is a valid result. See `data/graph/expected_notes.json`.

> **Checkpoint:** you can explain, for the note you ran, whether the conflict came from the **model** or was **caught by the graph**.

---

## Part 5: Test the graph (4 minutes, no model needed)

```text
Create an xUnit test project tests/Lab.Graph.Tests (net8.0) and add it to Lab.sln. It calls the running API
(GRAPH_BASE_URL, default http://localhost:5080) POST /api/validate-claim once per claim in data/graph/claims_sample.json
(find the repo root by walking up). For each claim compare the findings with expectedFindings: same set of (type, codes as an unordered set),
nothing extra, nothing missing. Print a table id, title, pass or fail, and the difference. Tests:
1. One xUnit theory case per claim, so each claim is its own test.
2. A code like "I10' OR 1=1 //" returns 400.
3. 31 codes returns 400.
4. An unknown code returns UNKNOWN_CODE (not 500).
5. Every finding has evidence.source and evidence.version (except UNKNOWN_CODE).
```

```bash
dotnet test tests/Lab.Graph.Tests --logger "console;verbosity=detailed"
```

| Result | Value |
|---|---|
| Claims that match expectation | / 15 |
| Findings without evidence | 0 |

> **If a claim fails,** is the **query** wrong, the **graph data** wrong, or the **expected file** wrong? Find out with a Cypher query in the browser before changing code.

> **Checkpoint:** 15 of 15, or you can name exactly why one differs.

---

## Part 6 (stretch): GraphRAG, and when not to bother

### Developer track: vector entry, graph expansion

```text
Add GET /api/graphrag?q=<text>: (1) call the same search code as /api/search with k=3 to get entry diagnosis codes;
(2) for each entry run ONE Cypher query that expands at most 2 hops over CONFLICTS_WITH, REQUIRES_ANY_OF and SUPPORTED_BY and returns the paths,
with LIMIT 25 and a parameter for the code; (3) turn the paths into short lines like "(E11.65) -[CONFLICTS_WITH]- (R73.03)";
(4) ask the chat model (Semantic Kernel, temperature 0, structured JSON) for what a coder should double-check, using ONLY those lines, each item citing one line;
(5) verify in code that every cited line exists in the subgraph and drop the rest. Never log the question or the answer.
```

Try `q=diabetes with high blood sugar`. **Honest check:** would hybrid search plus the validator alone have given the same answer? If yes, **do not add a graph** in a real project. A graph earns its cost when answers depend on **relationships, rules or multi-hop reasoning**, and when **explanations** matter to an auditor.

### QA track: attack the validator

- Send `{"dx":[],"lines":[]}`, a null body, and a line with a procedure that does not exist.
- Send `P-MIN` with `MOD-C` **and** `P-MIN2` without any modifier. Which finding should appear? Is the **order** of the lines important?
- Stop the instructor's server in your mind: what should your API return? Test it by setting a wrong `Neo4j:Uri` for a minute.
- List three **rules** that this sample graph does **not** contain but a real one must. Who owns keeping them current?

---

## Privacy and compliance notes (read once)

- The graph holds **rules, not patient data**. Keep it that way: a graph with patient nodes is a PHI system.
- Rules change each year. Every edge here has a `version` and a `source` so a result can be reproduced. Never edit a rule without bumping the version.
- Real code-edit data is **licensed**. Do not paste it into this lab.

## What you learned

- **A graph answers connection and rule questions** that vectors cannot.
- **Cypher reads like the picture you would draw.** Always pass parameters.
- **Evidence travels with the answer**: relationship, source, version.
- **Verify in code** applies here too: the graph checks the model's work.
- **If hybrid search already answers well, do not add a graph.**

## Final checklist

- [ ] My practice nodes are deleted (`MATCH (n:Practice {owner: $owner}) DETACH DELETE n`).
- [ ] `POST /api/validate-claim` returns findings with evidence.
- [ ] All Cypher uses parameters.
- [ ] `/api/suggest-codes` returns `graphFindings` and survives a graph outage.
- [ ] The Neo4j password is only in an environment variable.

## Next

**Day 4, Lab 8:** an **evaluation harness** with a **gate**. Everything you tested by hand in Labs 1 to 7 becomes one repeatable run that fails the build when quality drops.

---

## Troubleshooting

| Symptom | Likely cause | What to do |
|---|---|---|
| Browser cannot connect | Wrong address or port, or the server is not running | Ask the instructor; try `bolt://` not `neo4j://` |
| `The client is unauthorized` | Wrong password | Ask the instructor; make sure there are no spaces in the environment variable |
| API says `graph_unavailable` | The environment variable is not set **in the terminal that started the API** | Set it there, then restart the API |
| Empty results | Graph not loaded, or a typo in the code | Run the first query of Part 1: counts must be 61, 4 and 3 |
| `Neo.ClientError.Statement.SyntaxError` | Cypher version difference | Paste the first error line to Claude Code and ask for the Neo4j 5 syntax |
| Same conflict twice | Missing `a.code < b.code` | Part 2.2 |
| Slow query | Missing index or unbounded traversal | Constraints exist; always bound path depth and use `LIMIT` |
| Someone deleted the graph | Shared server | Tell the instructor; it reloads in seconds |
