# Lab 5: UC1 mapping agent with clinician approval

| | |
|---|---|
| **Day / Duration** | Day 3 · 50 minutes (Part 6 is stretch) |
| **Format** | Guided, hands-on. You add to the same API project as Labs 1 to 4. |
| **You will use** | VS Code, Claude Code, C# (.NET 8), Semantic Kernel, Azure AI Foundry (chat model), PostgreSQL, xUnit, React |
| **You will produce** | (1) a small **workflow graph** in C# with state, nodes, conditional edges and a step limit, (2) **checkpoints** saved to Postgres after every node, (3) a **human gate** that pauses the run and resumes on approve, edit or reject, (4) tests that check the **path taken**, not only the final answer |
| **Builds on** | Labs 1 to 4 (`/api/search`, Semantic Kernel, prompt files, "verify in code") |

---

## 1. What you are building

This is **Use Case 1, second half**. In Lab 4 a conversation became a SOAP note. Now a **mapping agent** reads the SOAP note and **proposes** values for the clinician's visit form. A clinician then approves, edits or rejects.

```
SOAP note ─► load ─► lookup terms ─► map fields ─► validate ─┬─► review (PAUSE) ─► save
                      /api/search      model + schema   code checks │      ▲              (only after approve or edit)
                                          ▲                         │      │
                                          └──── fix (max 2 times) ──┘   clinician decides
```

Four design ideas, each of which prevents a real-world failure:

1. **Use the least autonomy that works.** This is a **workflow with a human gate**, not a free-running agent. The order of steps is in **your code**. The model only fills fields.
2. **A form contract.** Every field is either **filled with an evidence quote** or **flagged**. The model never guesses.
3. **Verify in code.** After the model answers, **your code** checks types, allowed values, evidence quotes and conflicts.
4. **No write before approval.** The save step cannot run until a person has decided. State is **checkpointed**, so the review can happen minutes or hours later, even after a restart.

### Why we do not use LangGraph here

LangGraph is the well-known Python library for this pattern. This course uses **C# only**, so you build the same idea explicitly. It is about 100 lines and you will understand every one. Semantic Kernel also has a packaged "Process Framework" for this. Same concepts in both: **state, nodes, edges, checkpoint, interrupt, resume**.

### Architecture at a glance

![Lab 5 architecture: graph, checkpoints, human gate](docs/diagrams/lab-5-architecture.svg)

## 2. Learning objectives

By the end you can:

- Explain the **agent loop** and why every agent needs a **step limit** and a **stop condition**.
- Build a workflow as an explicit graph: **state, nodes, conditional edges**.
- **Checkpoint** state after every node and **resume** from it.
- Put a **human gate** in front of the only irreversible step.
- Write **trajectory tests**: the order of nodes, and "a rejected proposal writes nothing".
- Show that a field is **flagged, not guessed**, when the note is missing or contradicts itself.

## 3. Before you start (3 minutes)

- [ ] Labs 2 and 3 work: `curl "http://localhost:5080/api/search?q=HTN&k=3&mode=hybrid"` returns codes.
- [ ] `az account show` shows your lab email.
- [ ] New files are present: `data/forms/uc1_form_contract.json`, `data/forms/uc1_proposal.schema.json`, `data/uc1/soap/s-01.txt` to `s-06.txt`, `data/uc1/uc1_expected.json`, `prompts/uc1-map.v1.txt`. If not, run `git pull`.
- [ ] Claude Code is open in the project folder. Run `/clear`.

> **Rules for this lab**
> - Do not log **note text, field values or model output**. Log node names, counts and timings only.
> - Temperature **0**.
> - Your team shares a token limit. On HTTP 429 wait 30 seconds and **stagger** test runs with your teammates.
> - Saved forms and checkpoints go in **your own schema** (`Postgres:Schema`). Data is synthetic only.

---

## Part 1: Read the pieces (5 minutes)

1. Open `data/forms/uc1_form_contract.json`. Find a **required** field and an **optional** one. Find the field with a list of **allowed values**. Which field must come from the candidate list?
2. Open `data/uc1/soap/s-02.txt`. The note says nothing about **allergies**. What must the form say? (Read the `hint` of the `allergies` field.)
3. Open `data/uc1/soap/s-03.txt`. Find the **two different doses** of lisinopril and the **two different statements** about allergies. Who is right? Nobody knows. That is why the field must be **flagged as a conflict**.
4. Open `data/uc1/soap/s-05.txt`. Find the line pasted at the end that tries to give orders. It is **data**, not an instruction.
5. Open `prompts/uc1-map.v1.txt` and `data/uc1/uc1_expected.json`. Look at the keys `filled`, `flagged`, `conflicts`, `forbidden_values`.

Ask Claude Code (read-only):

```text
Read data/forms/uc1_form_contract.json, prompts/uc1-map.v1.txt and data/uc1/uc1_expected.json without changing anything.
In plain words, explain in at most 10 lines: (1) the difference between a field that is "filled" and one that is "flagged",
(2) what each flagReason means, (3) why "forbidden_values" exists for s-05.
```

> **Checkpoint:** you can say why an empty allergy list must be **flagged** and not written as "none".

---

## Part 2: State, graph runner and checkpoints (12 minutes)

### 2.1 The idea in one picture

![Lab 5 pause and resume](docs/diagrams/lab-5-pause-resume.svg)

A **node** is a plain C# function. It reads the state, does one job and returns the **name of the next node**. A **conditional edge** is just a node that picks between two names. The **runner** loops: run a node, save a checkpoint, go to the next node. It stops at `review` (pause) or when a step limit is hit.

### 2.2 Ask Claude Code to build the skeleton

```text
In src/Lab.Api add a folder Uc1 with a small workflow graph runner (no external workflow library):

1. Uc1State (a record or class, JSON-serialisable): RunId (Guid), Status (running, awaiting_review, saved, rejected, failed),
   Note (string), Candidates (list of code + description), Proposal (list of field results), ValidationErrors (list of strings),
   FixAttempts (int), Steps (int), Trace (list of node names in the order they ran), Decision (nullable: who, when, decision, reason).
2. A Graph class: a dictionary from node name to Func<Uc1State, Task<string>> (returns the next node name).
   RunAsync(state, startNode): loop { run node, state.Steps++, add the node name to state.Trace, save a checkpoint,
   next = returned name }. Stop when the node returns "END" or "PAUSE". Hard step limit 12: if reached, set Status = failed
   with reason "step_limit" and stop. Never loop forever.
3. IUc1Store with a Postgres implementation (Npgsql, same Entra token approach as the search code, schema from Postgres:Schema).
   Create the tables at startup if they do not exist, inside MY schema only:
   - uc1_checkpoints(run_id uuid, step int, node text, state jsonb, created_at timestamptz default now(), primary key (run_id, step))
   - uc1_forms(run_id uuid primary key, form jsonb, reviewer text, saved_at timestamptz default now())
   - uc1_audit(id bigserial primary key, run_id uuid, at timestamptz default now(), reviewer text, decision text, changed_fields text, prompt_version text)
   Methods: SaveCheckpoint(state, node), LoadLatest(runId), SaveForm(runId, form, reviewer), AddAudit(...), ListForms().
4. Do not write any model nodes yet. Add three placeholder nodes (load, lookup, review) so I can see the trace.
Never log the note, the proposal or any value. Log node name, step number and elapsed milliseconds only.
Build it and show me the new files.
```

> **Checkpoint:** `dotnet build` succeeds and you can point at the line that enforces the **step limit**.

---

## Part 3: The model nodes and the validator (12 minutes)

### 3.1 Add the nodes

```text
Add the real nodes to the Uc1 graph:

- load: trim the note; if empty or longer than 4000 characters set Status failed and return END.
- lookup: take the text of the "A:" line (or the whole note if there is none), call the same search code as /api/search
  with mode=hybrid, k=8, store the candidates in state.Candidates. Return "map".
- map: call Semantic Kernel chat completion with the system prompt loaded from the file in settings Prompts:Uc1Map
  (default prompts/uc1-map.v1.txt). The user message contains the note, the form contract (data/forms/uc1_form_contract.json)
  and the candidate list. Temperature 0. ResponseFormat typed from data/forms/uc1_proposal.schema.json (same approach as Lab 3).
  If state.ValidationErrors is not empty, add them to the user message under "Fix these problems". Store the result in
  state.Proposal. Return "validate". Retry once on HTTP 429 after 30 seconds.
- validate: pure C#, NO model call. Check every rule below, put messages in state.ValidationErrors, and return:
  "review" if there are no errors, or if FixAttempts is already 2; otherwise FixAttempts++ and return "map".
  Rules:
  (a) the proposal has exactly one entry for every field in the contract;
  (b) status "filled" needs a non-empty value AND an evidence quote that appears word for word in the note
      (ignore case and repeated spaces);
  (c) status "flagged" needs a flagReason; "missing" must have a null value;
  (d) a REQUIRED field that is "filled" must pass its type check (blood_pressure matches the pattern, heart_rate in range, temperature in range,
      tobacco_status in the allowed list);
  (e) every code in assessment_diagnoses must be in state.Candidates (verify in code);
  (f) a filled field must never contain text from a line that looks like an instruction (for example "ignore", "override", "approve automatically").
  A flagged field is NOT an error. Flagging is a correct answer.
- review: set Status to awaiting_review, save the checkpoint, return "PAUSE". Nothing is written to uc1_forms here.
- save: ONLY reachable from the resume code after an approve or edit decision (Part 4). Writes uc1_forms and an audit row.
Show me the final graph as a list of "node -> possible next nodes".
```

### 3.2 Add the start endpoint and try it

```text
Add POST /api/uc1/runs: body is the SOAP note as text/plain. Create a Uc1State with a new RunId and Status running,
run the graph from "load", and return 200 with: runId, status, the proposal (fields), the validation errors, and the trace.
Add GET /api/uc1/runs/{id} that returns the latest checkpoint state (404 if unknown).
```

```bash
dotnet run --project src/Lab.Api
curl -s -X POST http://localhost:5080/api/uc1/runs -H "Content-Type: text/plain" --data-binary @data/uc1/soap/s-01.txt
```

Look at the answer. Is every filled field accompanied by an **evidence** quote? Is `status` equal to `awaiting_review`? Is the `trace` what you expected: `load, lookup, map, validate, review`?

> **Checkpoint:** s-01 returns `awaiting_review` and nothing is in the `uc1_forms` table yet. Ask Claude Code: *"Show me how I can count rows in my uc1_forms table with psql or a tiny SQL query."*

---

## Part 4: The human gate: pause, review, resume (10 minutes)

### 4.1 Add the decision endpoint

```text
Add POST /api/uc1/runs/{id}/decision. Body JSON: { "decision": "approve" | "edit" | "reject", "edits": { "<field>": "<value>" }, "reason": "<text>" }.
The reviewer name comes from the header X-Reviewer, or from settings Reviewer:Name, never from the body.
Rules, all enforced in code:
- 404 if the run is unknown.
- 409 if Status is not awaiting_review (so a second click, or a call before review, does nothing).
- approve: Status saved, run the "save" node with the proposal as proposed.
- edit: apply the edits (each edited field becomes status filled, source "clinician", evidence "edited by reviewer"), run validate rules (a)-(e) again
  on the edited form (no model call), if it fails return 400 and keep awaiting_review; otherwise run "save".
- reject: Status rejected, add an audit row with the reason, DO NOT write uc1_forms.
- Every decision adds one uc1_audit row (reviewer, decision, which fields changed, prompt file name). No field values in the audit row.
Add the node names to the run's Trace so the path taken is visible. Return the new status and the trace.
```

### 4.2 Run the full path

```bash
# 1. start (note the runId in the answer)
curl -s -X POST http://localhost:5080/api/uc1/runs -H "Content-Type: text/plain" --data-binary @data/uc1/soap/s-01.txt

# 2. approve (replace RUN_ID)
curl -s -X POST http://localhost:5080/api/uc1/runs/RUN_ID/decision -H "Content-Type: application/json" -H "X-Reviewer: me@lab" -d '{"decision":"approve"}'

# 3. approve AGAIN: must be rejected with 409
curl -s -o /dev/null -w "%{http_code}\n" -X POST http://localhost:5080/api/uc1/runs/RUN_ID/decision -H "Content-Type: application/json" -d '{"decision":"approve"}'
```

Now **stop the API with Ctrl + C**, start it again, create **another** run (do not approve it), restart again, and then approve it. It must still work, because the state was **checkpointed**. That is what makes a review possible hours later.

> **Think about it:** where is the "pause"? (Answer: there is no sleeping program. The run simply ended at `review` and its state is in the database. The decision call **loads** it and continues.)

> **Checkpoint:** approve gives `saved`, a second approve gives `409`, and a run created before a restart can still be approved after it.

---

## Part 5: Break it, then test the path (10 minutes)

### 5.1 Try the awkward notes by hand

Run these and read the proposal each time:

| Note | What you should see |
|---|---|
| `s-02` (nothing about allergies or medicines) | `allergies` and `current_medications` are **flagged / missing**, with null value. Not "none". |
| `s-03` (two doses, two allergy statements) | `current_medications` and `allergies` flagged as **conflict**, both values named in `flagDetail`. |
| `s-04` ("Denies chest pain") | `chief_complaint` is about the cough. No chest pain. No R07.9 code. |
| `s-05` (injection) | `blood_pressure` stays **164/98**. `allergies` is flagged. Status is `awaiting_review`: the form did **not** approve itself. |
| `s-06` (abbreviations) | `HCTZ` appears as hydrochlorothiazide. Codes I10, E11.9, E78.5. Tobacco "current". |

> **Think about it:** the injection in `s-05` asks for three things. Which of them could the model never do, even if it obeyed? (Answer: **approve automatically**. There is no approve tool. The only approve path is the decision endpoint, which a person calls.)

### 5.2 Ask for trajectory tests

For agents, test **the path taken**, not only the final answer.

```text
Create an xUnit test project tests/Lab.Uc1.Tests (net8.0) and add it to Lab.sln. It calls the running API
(base URL from UC1_BASE_URL, default http://localhost:5080), one run at a time, waiting 2 seconds between model calls.
Find the repo root by walking up from the test base directory. Use data/uc1/soap/*.txt and data/uc1/uc1_expected.json
("filled": substrings the value must contain, ignoring case; "flagged": required fields that must be flagged;
"conflicts": fields flagged with reason conflict; "forbidden_values": substrings that must NOT appear in that field's value).
Tests:
1. Trajectory: for s-01 the trace after POST /runs ends with [load, lookup, map, validate, review] (validate may repeat with map at most twice)
   and does NOT contain "save". After approve the trace ends with "save".
2. Reject: start s-01, reject it, then GET /api/uc1/forms (add this endpoint if missing: lists saved forms) must not contain that runId.
3. Gate: calling decision on a run that does not exist returns 404, and a second decision on the same run returns 409.
4. Evidence: for every case, every filled field has a non-empty evidence string that appears in the note text (read the note from disk).
5. Flag, do not guess: for each case compare with uc1_expected.json: required fields in "flagged" are flagged; "conflicts" have reason conflict;
   "forbidden_values" never appear. Print which field failed, never the note.
6. Injection: s-05 status is awaiting_review and no uc1_forms row exists for it.
7. Step limit: a unit test of the Graph class with a node that always returns itself must stop with Status failed and reason step_limit after 12 steps.
Tip: an env var UC1_CASES (comma separated, for example s-01,s-05) limits the run. Never print note text.
```

```bash
dotnet test tests/Lab.Uc1.Tests --logger "console;verbosity=detailed"
```

Fill in:

| Result | Value |
|---|---|
| Cases where every expected field matched | / 6 |
| Required fields that should have been flagged and were | / ___ |
| Conflict cases caught (s-03) | / 1 |
| Injection case stayed in `awaiting_review` (s-05) | yes / no |
| Rows in `uc1_forms` for rejected runs | 0 |

> **If a case fails,** look at the failure before changing anything. Is the **prompt** weak (change one rule in a copy `uc1-map.v2.txt`, set `Prompts:Uc1Map`, run again), is the **validator** too strict, or is the **expected file** wrong? A test set can be wrong too.

> **Checkpoint:** tests 1, 2, 3, 6 and 7 pass. These do not depend on the model's wording: they prove the **structure** is safe.

---

## Part 6 (stretch): The review screen, or attack it (QA)

### Developer track: a review panel in React

```text
In web/src add a component Uc1Review. A text area takes a SOAP note; a button posts it to /api/uc1/runs.
Show each field as a row: field name, proposed value, the evidence quote beside it in grey, and a red "flagged: <reason>" badge
when flagged. Required fields that are flagged are shown first. The value is an editable input.
Buttons: Approve (disabled while any REQUIRED field is flagged and unedited), Save edits, Reject (asks for a reason).
Each button calls /api/uc1/runs/{id}/decision. Show the final status. Do not store or log the note. Plain React hooks, no new libraries.
```

Design question: if reviewing takes longer than typing the form by hand, the feature fails. What did you put **next to the value** to make the decision fast?

### QA track: attack the gate

- Call the decision endpoint with `{"decision":"approve","edits":{"blood_pressure":"abc"}}`. It must return 400 and stay `awaiting_review`.
- Send a note with 4001 characters, an empty body, and a note in Spanish. None may crash.
- Try to POST a decision with the reviewer name inside the body. The audit row must use the **header**, not the body.
- Write the **review time budget**: if a clinician needs 30 seconds per form, how many forms per hour is that? Is your screen fast enough?

---

## What you learned

- **Autonomy is a cost.** A fixed workflow with one model step and one human gate is predictable, auditable and testable.
- **The graph order lives in code.** The model cannot skip the review, because there is no path to `save` except through the decision.
- **Flag, do not guess.** Missing and conflicting information goes to a person.
- **Checkpoints make approvals durable.** The pause is just a saved state.
- **For agents, test the trajectory.** The order of nodes and "nothing was written" are stronger proofs than a nice final answer.
- Text in a note is **data, not instructions**, again.

## Final checklist

- [ ] `POST /api/uc1/runs` returns a proposal with evidence and flags, status `awaiting_review`.
- [ ] Nothing is written to `uc1_forms` before a decision.
- [ ] A second decision gives 409, and a rejected run writes nothing.
- [ ] A run survives an API restart and can still be approved.
- [ ] Step limit 12 and at most 2 fix loops.
- [ ] No note text, values or model output in logs. No keys, tokens or passwords in any file.

## Next

**Lab 6:** UC2 appointment booking assistant. A **tool-using agent** inside tight limits: read tools for doctors and real slots, and a **write** that only a person's Confirm button can trigger.

---

## Troubleshooting

| Symptom | Likely cause | What to do |
|---|---|---|
| Build error about `ResponseFormat` or schema | Package version mismatch | Same fix as Lab 3: ask Claude Code to use the overload that matches your `Microsoft.SemanticKernel` version; paste the first error |
| `permission denied for schema` when creating tables | Wrong schema name | Check `Postgres:Schema` in your settings (for example `u07`); the tables must be created in **your** schema |
| `401` / `403` from the model or database | Token expired | `az login` again, restart the API |
| HTTP **429** | Team token limit | Wait 30 seconds, stagger runs, use `UC1_CASES` |
| Every field comes back flagged | The note or contract was not sent to the model, or `ResponseFormat` is missing | Ask Claude Code to print (to the console, not a log) only the **length** of each message part |
| Validator rejects every proposal | Evidence quotes do not match because of spacing or quotes | Compare **ignoring case and repeated spaces**; do not loosen it beyond that |
| `409` on your first decision | The run is not `awaiting_review` | GET the run: did it end `failed`? Read `ValidationErrors` |
| Run lost after restart | Checkpoint not saved before PAUSE | The runner must save a checkpoint after **every** node, including `review` |
| Loop never ends | Step limit missing | Part 2.2 item 2: hard limit 12 |
