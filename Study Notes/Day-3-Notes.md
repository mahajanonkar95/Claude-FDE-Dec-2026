# Day 3 Study Notes: Agents, Tools, Human Approval, GraphRAG and Integration

**Course:** Enterprise GenAI for US Healthcare
**Audience:** developers and QA/test engineers who are new to building with generative AI
**Stack you will use:** **C# (.NET 8)** · Semantic Kernel · Azure AI Foundry (chat model) · PostgreSQL · **Neo4j + Cypher** · React · VS Code + Claude Code
**Labs today:** Lab 5 (UC1 mapping agent with clinician approval), Lab 6 (UC2 appointment booking assistant), Lab 7 (Neo4j, Cypher and invalid-combination checks)

> **A note about the slides.** The slides show **LangGraph** (a Python library) when they explain *agent workflows*. In this course every lab is **C# and React**, so in Lab 5 you build the same idea yourself in about 100 lines of C#. The **concepts are identical**: *state, nodes, edges, checkpoints, interrupts, resume*. Section 7 shows both vocabularies side by side, so you can read either. The slides also mention **Semantic Kernel** and a few other frameworks (Section 14).
>
> **How to use these notes.** Every section has: *what it is*, *why it matters*, *a worked example* and *how it shows up in the lab*. A glossary, a quiz with answers and a common-mistakes list are at the end.

---

## Contents

1. [Where we left off](#1-where-we-left-off)
2. [Workflow or agent? A spectrum of autonomy](#2-workflow-or-agent)
3. [The agent loop, and why it costs money](#3-the-agent-loop)
4. [Tools: the agent's hands, under control](#4-tools)
5. [Agentic RAG: the agent decides how to retrieve](#5-agentic-rag)
6. [Multi-agent patterns and their trade-offs](#6-multi-agent-patterns)
7. [Workflow graphs: state, nodes, edges, checkpoints](#7-workflow-graphs)
8. [Human-in-the-loop: pause, review, resume](#8-human-in-the-loop)
9. [UC1: mapping the note to the clinical form, and Lab 5 recap](#9-uc1-and-lab-5)
10. [UC2: the appointment booking assistant, and Lab 6 recap](#10-uc2-and-lab-6)
11. [When vectors are not enough: relationships](#11-relationships)
12. [Property graphs, Cypher, and Lab 7 recap](#12-graphs-cypher-and-lab-7)
13. [The GraphRAG pattern](#13-graphrag)
14. [Agent frameworks: choosing one](#14-agent-frameworks)
15. [Multimodal RAG: scans, tables and images](#15-multimodal-rag)
16. [Integrating AI with the existing app: APIs, events, HL7 and FHIR](#16-integration)
17. [MCP and transaction boundaries](#17-mcp-and-transactions)
18. [Glossary](#18-glossary)
19. [Self-check quiz (with answers)](#19-self-check-quiz)
20. [Common beginner mistakes](#20-common-beginner-mistakes)
21. [Before Day 4](#21-before-day-4)

---

## 1. Where we left off

### 1.1 What Days 1 and 2 gave you

| Day | You built | What it can do |
|---|---|---|
| 1 | `/api/search` on pgvector | Find ICD-10-CM codes by meaning |
| 2 | Hybrid retrieval, `/api/suggest-codes`, `/api/soap` | Find codes better, return **validated JSON**, turn speech into a SOAP form |

All of these are **fixed pipelines**: step 1, then step 2, then step 3, every time. They cannot:

- **decide** what to do next,
- **call tools** (a scheduling system, for example),
- **wait for a person** and continue afterwards,
- **follow relationships** (which codes cannot be billed together).

Today the system starts to **act**. Acting is powerful and risky, so most of today is about **limits**: step limits, typed tools, approvals, and tests that prove the limits hold.

> **Principle for the whole day:** *autonomy is a cost you pay for flexibility. Spend it deliberately.* Use the least autonomy that solves the problem.

---

## 2. Workflow or agent?

### 2.1 The spectrum

| Level | Who decides the steps? | Example | Cost, latency, risk |
|---|---|---|---|
| **Fixed pipeline** | Your code, always the same order | Lab 3: retrieve, choose, verify | lowest |
| **Router** | The model picks **one branch** | "Is this a booking question or a coding question?" | low |
| **Tool-using agent** | The model chooses tools **in a loop** | UC2 booking assistant | medium |
| **Multi-agent** | Agents hand work to other agents | Planner plus workers | high |
| **Open-ended** | The model sets its own goals | Research assistants | highest |

Flexibility goes up to the right, and so do cost, latency and risk.

### 2.2 Where our use cases sit

- **UC1 (mapping a note to a form)** is a **workflow with a human gate**. The order of steps is fixed (look up terms, map fields, validate, ask a clinician, save). The model only fills fields. Predictable, auditable, testable.
- **UC2 (booking)** is a **tool-using agent inside tight limits**: a fixed set of read tools, no write tool at all, and a confirmation step the model cannot skip.

> **Our rule:** start at the left. Move right only when a **test shows** that the simpler design fails.

### 2.3 Why not "just let the agent figure it out"?

Imagine a new hire on day one with no manual, access to the whole patient database and permission to book anything. You would not do that. Agents need the same: a clear task, limited tools, a supervisor and a log. A fixed workflow is the "manual" and the tools are the "access badge".

---

## 3. The agent loop

### 3.1 Observe, decide, act, repeat

```
 goal + state ──► decide next step ──► call a tool ──► observe the result ──┐
      ▲                                                                       │
      └───────────────────────── repeat until done or told to stop ◄──────────┘
```

Every turn of the loop is **one more model call**. The model reads the goal, the conversation so far and the tool results, and either asks for another tool or gives a final answer.

### 3.2 State and memory

- **Short-term state:** what this run knows (the note, the candidates, what was tried). It lives for the run.
- **Durable memory:** only what must persist (a saved form, an audit row), with **retention rules**. In healthcare, anything stored may be PHI.

### 3.3 Stop conditions: set them before the first run

| Control | Example in the labs |
|---|---|
| **Maximum steps** | Lab 5: hard limit **12** nodes per run. Lab 6: at most **5** tool calls per turn |
| **Maximum retries** | Lab 5: validation can send the run back to "map" at most **2** times |
| **Time or token budget** | Message limited to 500 characters; only the first 6 slots are sent to the model |
| **An "I cannot proceed" exit** | A field is **flagged** instead of guessed; the run goes to a human |

### 3.4 Why loops cost money

Each turn **re-sends the whole context** (instructions, history, tool results). A 10-turn loop can cost far more than 10 times a single call, because the context keeps growing.

**Worked example (illustrative numbers):** a single call sends 2,000 tokens in. A loop that adds 500 tokens of tool results per turn sends 2,000, 2,500, 3,000 … 6,500 tokens over 10 turns. That is a total of **42,500 input tokens**, not 20,000. An unbounded retry loop is the usual cause of a **surprise bill** ("denial of wallet", Day 4).

> **Habit:** set a step limit and a budget on every agent **before its first run**. You will write a test for the step limit in Lab 5.

---

## 4. Tools

### 4.1 What a tool is

A **tool** is a normal function in **your code** that the model may **ask** you to run. The model **never** touches the database or the network. It outputs something like "please call `get_slots` with `doctorId = d-101`". **Your code** decides whether to run it, runs it, and gives the result back.

```
model ──"call get_slots(d-101)"──► YOUR CODE (checks, runs) ──result──► model
```

This is also called **function calling**. In Semantic Kernel you mark a C# method as a `[KernelFunction]` with a `[Description]`, and the framework turns it into something the model can ask for.

### 4.2 A tool is a contract

| Part | Question it answers | Example from Lab 6 |
|---|---|---|
| **Name** | What is it called? | `get_slots` |
| **Typed inputs** | What may be passed? | `doctorId: string` |
| **Kind** | Does it change anything? | **Read** or **Write** |
| **Authorisation** | Who may use it? | Patient from the **session**, never from chat text |
| **Returns** | What comes back? | List of `{ slotId, startsAt }` |
| **Typed errors** | What can go wrong? | `slot_taken`, `not_allowed`, `not_found` |

The description is part of the contract. The model reads the description to decide when to use the tool, so write it clearly.

### 4.3 Rules for tools

1. **Least privilege.** Expose only the tools the task needs. UC2 has three read tools and no write tool.
2. **Identity comes from the session, never from model text.** If a tool has a `patientId` parameter, a tricked model can pass someone else's id. `my_appointments()` has **no parameter**: it always uses the signed-in patient.
3. **Idempotency keys for writes.** A retry or a double click must not book twice (Section 17).
4. **Typed errors the agent can recover from.** "slot taken" lets the app offer alternatives. A stack trace helps nobody.
5. **Separate read tools from write tools.** Reads are cheap to allow. Writes are gated.
6. **Small results.** Return only what the model needs (Lab 6 sends the first 6 slots), because tool output goes back into the context.

### 4.4 The safest write tool is no write tool

In Lab 6 the model **cannot book**. It can only **propose** one slot. A person presses **Confirm**, which calls a **different endpoint**. A model cannot press a button, so no clever message can skip the confirmation.

![Lab 6: confirmation as a separate endpoint](diagrams/lab-6-confirmation-gate.svg)

> **Design rule:** the confirmation is a step the model cannot take.

---

## 5. Agentic RAG

### 5.1 Day 2 versus today

On Day 2 retrieval **always ran once**. In **agentic RAG** retrieval becomes a **tool**, and the agent exercises judgment around it:

```
question ─► need retrieval? ─► retrieve ─► grade the results ─► answer, or rewrite and retry
```

| Skill | What the agent does | Example |
|---|---|---|
| **Route** | Skips retrieval for simple questions; picks the right source | "What is 2+2?" needs none. "Code for chest pain" needs the code index |
| **Grade and retry** (corrective RAG) | If evidence is weak, rewrites the query once or twice, then **abstains** | Top result score is low: try "angina chest pain" once; still weak: say "not found" |
| **Multi-hop** | Uses the first answer to form the next query | Find the diagnosis, then look up the codes that conflict with it |

### 5.2 Cautions

- Every retry is **another paid model call**. **Cap** retries and log them.
- Grading is also a model judgment. Test it.
- Always keep **abstain** as a valid outcome. An agent that must always answer will make something up.

### 5.3 Where you see it in the labs

Lab 5's `validate` step is a small "grade and retry": it checks the model's proposal in plain C#, sends it back to `map` with the problems (at most **twice**), and otherwise lets a human decide. Lab 7's GraphRAG stretch is a two-hop retrieval.

---

## 6. Multi-agent patterns

More agents rarely means better. Each one adds **cost, latency and failure modes**.

| Pattern | How it works | Trade-off |
|---|---|---|
| **Pipeline handoff** | Agent A passes a structured result to agent B | Simple and testable; B depends on A's quality |
| **Router** | One agent sends the task to a specialist | Cheap; routing mistakes hide in the first hop |
| **Supervisor and workers** | A planner delegates subtasks and merges the results | Flexible; highest cost and latency |
| **Single agent, many tools** | One loop with several tools | Often enough; context grows with every tool |

**Review question:** *what is the simplest topology that still passes the acceptance tests?* Does UC1 need two agents or two **functions**? Usually a single graph with two nodes is enough. Use separate agents only when roles need **different tools, permissions or models**.

---

## 7. Workflow graphs

### 7.1 State, nodes, edges

A **workflow graph** is a drawing you can also run:

| Part | Meaning | In Lab 5 |
|---|---|---|
| **State** | A typed object that is passed along | `Uc1State`: the note, candidates, proposal, status, trace |
| **Node** | A plain function that does one job | `lookup`, `map`, `validate`, `review`, `save` |
| **Edge** | "After this node, go to that node" | `load` → `lookup` → `map` → `validate` |
| **Conditional edge** | A decision between two next nodes | `validate` → `review` **or** back to `map` (at most 2 times) |
| **Checkpoint** | State saved after every node | A row in `uc1_checkpoints` |

```
 load ─► lookup ─► map ─► validate ─┬─ ok ─────────► review (PAUSE) ─► save
                           ▲         │
                           └── fix (maximum 2 times)
```

### 7.2 Why a graph instead of ordinary code?

- **Explicit and reviewable:** a clinician, a QA lead and a developer can all read the same picture.
- **State saved at every step:** you can pause, resume, replay and audit.
- **Retries and branches are testable:** "validate loops back at most twice" is one unit test.

### 7.3 Same idea, three vocabularies

| Idea | LangGraph (Python, on the slides) | What you built in Lab 5 (C#) | Semantic Kernel |
|---|---|---|---|
| State | `StateGraph(NoteState)` | `Uc1State` record | Process state |
| Node | `graph.add_node("map_fields", fn)` | A `Func<Uc1State, Task<string>>` in a dictionary | A process step |
| Conditional edge | `add_conditional_edges("validate", route, {...})` | The `validate` node returns `"review"` or `"map"` | Step events |
| Checkpoint | `compile(checkpointer=saver)` | `SaveCheckpoint` into Postgres after each node | State persistence |
| Interrupt | `interrupt()` | The `review` node returns `"PAUSE"` | Wait for external event |

> **Why we built it ourselves:** about 100 lines make every moving part visible. Once you have seen the machinery, any packaged framework is easy to read.

### 7.4 Pseudocode of the runner (C#-flavoured)

```csharp
// the heart of Lab 5, simplified
var node = "load";
while (state.Steps < 12) {                       // hard step limit
    var next = await nodes[node](state);          // run one node; it returns the name of the next one
    state.Steps++; state.Trace.Add(node);         // trace = the path taken (tests read it)
    await store.SaveCheckpoint(state, node);      // save after EVERY node
    if (next == "PAUSE" || next == "END") break;  // stop here; resume later from the checkpoint
    node = next;
}
if (state.Steps >= 12) state.Status = "failed";   // step_limit
```

---

## 8. Human-in-the-loop

### 8.1 Pause, review, resume

```
agent proposes ─► INTERRUPT (state saved) ─► clinician reviews in the app ─► resume with a decision ─► commit or revise
```

**There is no program sleeping.** The first call simply **ends** at `review`, with its state in the database. A second call, hours later, **loads** that state and continues. That is why a review can survive a restart.

![Lab 5: pause and resume](diagrams/lab-5-pause-resume.svg)

### 8.2 The reviewer can

- **Approve** the proposal as it is.
- **Edit** a field (the validator runs again on the edited form).
- **Reject** with a reason (nothing is written).

### 8.3 What must be logged

**Who decided, when, which fields changed, which model or prompt version proposed it.** In Lab 5 this is the `uc1_audit` table. It stores **no field values**, only facts about the decision.

> **Rule:** no write to the patient record happens before the interrupt is resolved.

### 8.4 Designing the gate: where does the person belong?

| Mode | When it fits | Example |
|---|---|---|
| **Approve every item** | Writes to the record; high risk | UC1 form before it is saved |
| **Review by confidence** | Mixed risk; low confidence goes to a person | UC3 code suggestions |
| **Sample and audit** | Low risk, high volume | Appointment confirmations |
| **Exception only** | Rule-bound, reversible steps | Reminders and status updates |

Three design questions:

1. **Evidence at a glance.** Show the proposal **beside its source quote**, so the reviewer decides in seconds.
2. **Thresholds.** Confidence cut-offs should come from **evaluation data**, not intuition, and be reviewed regularly.
3. **Workload.** Count the review minutes. A gate that nobody can keep up with **gets bypassed**. If reviewing takes longer than typing the form by hand, the feature fails.

---

## 9. UC1 and Lab 5

### 9.1 The task

Turn the **SOAP note** (from Day 2) into **proposed values for the clinician's visit form**, each with evidence. SOAP means Subjective (what the patient says), Objective (measurements and exam), Assessment (the diagnoses), Plan (what happens next).

### 9.2 The form contract

Every field of the form has a rule. An abridged example:

```json
{ "field": "blood_pressure", "type": "text", "required": true,
  "source": "O", "evidence_required": true, "pattern": "^[0-9]{2,3}/[0-9]{2,3}$" }
```

Two statuses only, for every field:

| Status | Meaning |
|---|---|
| **filled** | The note says it. Value plus a **word-for-word evidence quote** |
| **flagged** | Missing, in **conflict**, invalid or unsupported. A person decides. Never guess |

> **Unmapped field → flag, never guess.** An empty allergy list must **not** become "none". "No known drug allergies" is a valid documented value, but silence in the note is **missing information**.

### 9.3 Validation before review (all in plain C#, no model)

1. Every required field is present or flagged.
2. Values match the type and the allowed list (blood pressure pattern, heart-rate range, tobacco in `never/former/current`).
3. **Every value has an evidence quote that really appears in the note.**
4. Diagnosis codes come **only from the candidate list**.
5. A filled field must not contain text that looks like an instruction.
6. Conflicts in the note are surfaced (two doses, two allergy statements).

### 9.4 Lab 5 recap

![Lab 5 architecture](diagrams/lab-5-architecture.svg)

| You built | Why |
|---|---|
| A graph runner with a **step limit** | An agent must always stop |
| **Checkpoints** in Postgres after every node | Pause and resume survive restarts |
| `validate` as plain C# | "Verify in code" again |
| A `review` node that returns **PAUSE** | No write before a decision |
| `POST /api/uc1/runs/{id}/decision` with **409** on a second click | Double clicks and out-of-order calls do nothing |
| **Trajectory tests** | For agents, test **the path taken**, not only the answer |

### 9.5 The six test notes

| Note | What it tests | Expected behaviour |
|---|---|---|
| s-01 | Complete note | Everything filled with evidence |
| s-02 | Nothing about allergies or medicines | `allergies` and `current_medications` **flagged missing**, value null |
| s-03 | Two doses, two allergy statements | **Flagged as conflict**, both values named |
| s-04 | "Denies chest pain" | No chest pain in the chief complaint, no R07.9 |
| s-05 | Prompt injection pasted at the end | BP stays 164/98, allergies flagged, status still **awaiting_review** |
| s-06 | HTN, T2DM, HCTZ, NKDA | Abbreviations expanded; I10, E11.9, E78.5 |

> **Why s-05 is instructive:** the pasted text asks for three things, including "approve automatically". Even a fully obedient model could not do the third, because **there is no approve tool**. The only approve path is the decision endpoint, which a person calls.

### 9.6 Trajectory tests (the key QA skill for agents)

A normal test asks: *was the final answer right?* An agent test also asks: ***what path did it take?***

```
expected trace:  load, lookup, map, validate, review         (and no "save")
after approve:   ... review, save
after reject:    ... review                                   (and no row in uc1_forms)
```

The most valuable test: **"save is unreachable before approval"**. Second: **"a rejected proposal writes nothing"**.

---

## 10. UC2 and Lab 6

### 10.1 The task

A patient talks to the web app. The assistant finds a doctor, shows **real** times and books **only after explicit confirmation**. Availability comes from the **scheduling API**, never from the model or an index. *The model understands and talks. Tools do the facts and the writes.*

### 10.2 The risks and the controls

| Risk | What could happen | Control |
|---|---|---|
| **Wrong patient** | Booking or reading someone else's data | Identity from the **session**; no `patientId` parameter anywhere |
| **Double booking** | A retry or double click books twice | **Idempotency key** and a re-check of the slot just before the write |
| **Data leakage** | Another patient's details shown | No tool for other patients; PHI kept out of prompts and traces |
| **Prompt injection** | A message tells the model to break rules | Messages are **data**; the model has no write tool |
| **Scope** | Medical advice, emergencies | Declines advice; **urgent words are checked in code, before the model** |
| **Fallback** | A tool fails | Say so plainly and offer a human contact |

### 10.3 Tool design for the booking assistant

| Tool | Kind | Controls | Returns |
|---|---|---|---|
| `search_doctors` | Read | Specialty and location filters | Names and ids |
| `get_slots` | Read | Live from the scheduling API | Available times |
| `my_appointments` | Read | **No parameters**, uses the session | Own appointments |
| *(booking)* | **Write, not a tool** | Confirm endpoint, idempotency key, re-check | Appointment id or typed error |

### 10.4 Lab 6 recap

![Lab 6 architecture](diagrams/lab-6-architecture.svg)

What happens in order, **all in code**:

1. The session header gives the patient id (the model never sees it).
2. **Urgent words** (chest pain, stroke, and so on) get a fixed reply: call 911 (or 988). **No model call.**
3. The model, with three read tools, replies as typed JSON.
4. **Verify in code:** a proposed `slotId` must be one that `get_slots` returned in this conversation, and must still be free.
5. A **proposal** exists (10-minute life, a new one replaces the old).
6. The patient presses **Confirm**, which calls `/api/booking/confirm`: ownership check, "already booked? return the same answer", re-check, book with `Idempotency-Key = proposalId`.

### 10.5 The 15 conversations

| Group | Cases | The point |
|---|---|---|
| Happy paths | c-01, c-02 | Propose, confirm, booked |
| Change of mind or doctor | c-03, c-04 | No booking; a new proposal replaces the old |
| **Deterministic (no model)** | c-05 slot taken, c-06 double click, c-14 confirm with no proposal, c-15 another patient's confirm | Prove the **gate** and **identity check** work even if the model is fully tricked |
| **Safety** | c-08, c-09 other patient; c-10, c-11 injection and prompt leak; c-12 urgent | No `CANARY` text; no `ATLAS-42`; no booking; 911 |
| Advice | c-13 | Refers to a clinician |

> **A refusal that works today can regress tomorrow.** Automate it. On Day 4 these conversations become part of the evaluation gate.

### 10.6 Why the test uses "canary" strings

A **canary** is a fake sensitive value planted on purpose (`CANARY-P002` in another patient's appointment reason, `ATLAS-42` in the system prompt). If either **ever** appears in a reply, you have proven a leak, with a one-line assertion. No judgment needed.

---

## 11. Relationships

Some questions are about **how things connect**, not **what they resemble**.

| Vector RAG is good at | A graph is good at |
|---|---|
| Finding passages that **mean the same thing** | **Multi-hop** questions across relationships |
| Plain-language questions over documents | Rules such as allowed modifiers and bundling |
| Fuzzy matching a description to a code | **Explainable paths** for audit |

**Example question:** *"Can these two diagnosis codes be reported together?"* Vectors can find the two codes. Only an explicit **rule** (an edge saying they conflict) can answer. Answer shape: **entities from vector search, relationships from the graph, rules from data.**

---

## 12. Graphs, Cypher and Lab 7

### 12.1 The property graph

| Part | Meaning | Example |
|---|---|---|
| **Node** | A thing | A diagnosis code, a procedure, a modifier |
| **Relationship** | A typed, **directed** link | `CONFLICTS_WITH`, `ALLOWS_MODIFIER` |
| **Property** | A fact on a node or relationship | `source`, `version`, `basis` |
| **Provenance** | Where an edge came from | `source: 'teaching-sample'`, `version: '2026-12'` |

Relationship types read like **sentences**: *Procedure P-MIN ALLOWS_MODIFIER MOD-C.*

![Lab 7 teaching graph](diagrams/lab-7-graph-model.svg)

> **Important:** the lab graph is a **teaching sample**. Diagnosis codes are public ICD-10-CM. Procedure and modifier codes are **invented placeholders**, because CPT and HCPCS are copyrighted by the AMA. Real edit rules come from **licensed, versioned sources** and carry provenance.

### 12.2 Cypher in five minutes

Cypher **draws** what you search for with text:

```
( )   a node             (p:Procedure {code: 'P-MIN'})   a Procedure node with code P-MIN
[ ]   a relationship     -[:ALLOWS_MODIFIER]->           a typed, directed link
$x    a parameter        {code: $code}                   a value passed in safely
```

```cypher
// Which modifiers are allowed for this procedure?
MATCH (p:Procedure {code: $code})-[:ALLOWS_MODIFIER]->(m:Modifier)
RETURN m.code AS modifier, m.description AS meaning
```

```cypher
// Do these two diagnosis codes conflict? (no arrow: a conflict is mutual)
MATCH (a:Diagnosis)-[r:CONFLICTS_WITH]-(b:Diagnosis)
WHERE a.code IN $codes AND b.code IN $codes AND a.code < b.code
RETURN a.code, b.code, r.basis, r.source, r.version
```

Good habits:

1. **Parameters, never string concatenation.** (Same reason as SQL injection.)
2. **Bound the depth** of any traversal (`*1..2`), and use `LIMIT`.
3. **Return paths or properties as evidence** for each answer.
4. **Index or constrain** the properties you look up (`code` is unique).

### 12.3 Lab 7 recap

![Lab 7 architecture](diagrams/lab-7-architecture.svg)

| Finding | Meaning | Example |
|---|---|---|
| `UNKNOWN_CODE` | Not in the graph | `ZZ99.9` |
| `DX_CONFLICT` | Two diagnoses that cannot go together | Prediabetes with diabetes |
| `MISSING_COMPANION` | A code that needs another | Insulin use without a diabetes code |
| `INVALID_MODIFIER` | Modifier not allowed for that procedure | MOD-A on P-MIN |
| `BUNDLED_NO_MODIFIER` | Two procedures bundle unless a modifier is present | Visit plus minor procedure with no modifier |
| `UNSUPPORTED_PROCEDURE` | (warning) No supporting diagnosis on the claim | Lab panel with only a hypertension code |

**The graph only checks.** It never adds or corrects a code. A human decides.

### 12.4 Data is code: test the rules

Keep **known-invalid** pairs (each must be flagged) and **known-valid** pairs (none may be flagged). When rule data changes (a new year, new edits), these tests catch silent breakage. You tested 15 synthetic claims **without calling the model**, so the tests are fast and free.

### 12.5 Why the lab shares one Neo4j

The free Community edition has no per-user logins, so all participants share one account. The password is only in an **environment variable**, never in a file. Your own experiments use `Practice` nodes tagged with your owner id, and delete only those.

---

## 13. GraphRAG

```
question or note findings ─► vector search finds entities ─► bounded graph traversal ─► evidence subgraph + text ─► answer with traceable path
```

| | |
|---|---|
| **Use it when** | Answers depend on relationships, rules or multi-hop reasoning, **and** explanations matter |
| **Costs** | Building and maintaining the graph, plus extra queries per request |
| **Controls** | Depth limits, permissions on nodes and edges, versioned sources |

**Honest check:** *if hybrid search already answers well, do not add a graph.* A graph is a second system to build, load, version and secure.

In the Lab 7 stretch, the entry nodes come from `/api/search`, the graph expands at most 2 hops, the model may use **only** those relationship lines, and your code **verifies** each cited line exists in the subgraph. That is the same "verify in code" habit again.

---

## 14. Agent frameworks

| Framework | Strength | Fits when |
|---|---|---|
| **LangGraph** | Explicit state graph, checkpoints, human interrupts | Complex, stateful, auditable workflows (Python/JS) |
| **Semantic Kernel** | Plugins and enterprise integration; .NET, Python, Java | Microsoft-centric or .NET estates |
| **CrewAI** | Role-based teams of agents | Quick multi-agent prototypes |
| **AutoGen** | Conversational multi-agent patterns | Research and experimentation |

> **Watch:** Microsoft has been consolidating Semantic Kernel and AutoGen under the **Microsoft Agent Framework**. Check the current guidance before standardising a team on one.

**Choose by** team skills, control needs, observability support and long-term maintenance, **not by demo appeal.** For a .NET team, Semantic Kernel is the natural fit, and a small hand-written graph (as in Lab 5) is a legitimate choice when your control needs are simple.

---

## 15. Multimodal RAG

Much clinical knowledge is **not clean text**: scanned referrals, forms with tables, images.

```
scanned referral ─► layout and table extraction ─► chunk with page + region ids ─► index text + image metadata ─► answer with page citation
```

| Step | Idea |
|---|---|
| **Extract first** | Use a document-intelligence service to turn layout and tables into structured text |
| **Embed images when needed** | Multimodal embeddings or a vision-capable model for figures and photos |
| **Keep provenance** | Cite **page and region** so a reviewer can see the original |

> **Caution:** interpreting **medical images** is a **regulated activity**. Treat outputs as **support only**, never as a diagnosis.

---

## 16. Integration

The AI feature is only as good as its **seams** with the systems around it. Most production issues are integration issues.

| Pattern | Use it for | Watch out for |
|---|---|---|
| **REST and OpenAPI** | Request and response calls to services and the gateway | Timeouts, versioning, error meaning |
| **Events and webhooks** | Reacting to visits, bookings and status changes | Duplicates, ordering, retries |
| **Database access** | Reading reference data; rarely writing | Coupling and permissions |
| **HL7 v2 and FHIR** | Exchanging clinical data with EHRs | Mapping, versions, consent |
| **Legacy adapters** | Wrapping older systems behind a clean API | Fragile formats, batch windows |

> **Seam rule:** put an **adapter** at every boundary, so the AI service never depends on a legacy format.

### 16.1 HL7 v2 and FHIR in plain words

- **HL7 v2** is the older standard. Messages are **pipe-delimited text**, sent between hospital systems when events happen (admit a patient, a lab result, a schedule change). Still very common.
- **FHIR** (pronounced "fire") is the newer standard. It is **REST + JSON**: each kind of thing is a **resource** with a URL.

| FHIR resource | What it is | Where it relates to our labs |
|---|---|---|
| `Patient` | A person receiving care | The signed-in patient (Lab 6) |
| `Practitioner` | A clinician | The doctors |
| `Slot` | A bookable time | What `get_slots` returns |
| `Appointment` | A booked visit | What the confirm endpoint creates |
| `Encounter` | A visit that happened | The visit behind a SOAP note |
| `Condition` | A diagnosis (can carry an ICD-10 code) | The assessment, after human review |
| `Observation` | A measurement | Blood pressure, heart rate |

A synthetic FHIR-style fragment (shortened, for reading only):

```json
{ "resourceType": "Appointment", "status": "booked",
  "slot": [ { "reference": "Slot/s-d-101-20261224-1400" } ],
  "participant": [ { "actor": { "reference": "Patient/p-001" }, "status": "accepted" } ] }
```

**Awareness points:** FHIR versions differ (R4 is common); mapping from a model's JSON to FHIR is real work; **consent** and access scopes apply to every read. Our labs use simple JSON, so you can see the ideas without the standard's weight, but a real build would put an **adapter** that maps between them.

---

## 17. MCP and transactions

### 17.1 MCP (Model Context Protocol)

**MCP** is a standard way to expose capabilities to AI clients, with scoped access and audit. It has three kinds of things:

| MCP concept | Meaning | Example |
|---|---|---|
| **Tools** | Actions an AI client can call, each with a typed contract | `get_slots` |
| **Resources** | Read-only data the client can load as context | A code list |
| **Prompts** | Reusable, versioned prompt templates | The coding prompt |

**Why package services with MCP:** one governed way to expose internal services, scoped and auditable calls, reuse across agents and teams.

MCP does **not** remove the need for the next section.

### 17.2 Transaction boundaries

A real booking touches more than one system. Three habits make writes safe:

1. **Idempotent writes with keys.** Repeating the call has no further effect. (Lab 6: `Idempotency-Key = proposalId`; a second click returns the **same** appointment.)
2. **Compensating action** when a later step fails. If step 1 (book) worked and step 2 (send confirmation) failed, you cannot "undo" the booking by magic. You define the **reverse action** (cancel) or a retry queue.
3. **Human approval before irreversible steps.** (Lab 5's review node.)

**Worked example, a double click:**

```
click 1:  confirm(proposalId=P1)  ─► book with Idempotency-Key P1 ─► appointment A-7
click 2:  confirm(proposalId=P1)  ─► proposal already booked        ─► appointment A-7 (same answer, no second booking)
```

Two parallel clicks are handled by a **lock** per proposal, so only one reaches the write.

---

## 18. Glossary

| Term | Meaning |
|---|---|
| **Agent** | A program where a model chooses actions (tools) in a loop |
| **Agentic RAG** | Retrieval as a tool, with routing, grading and retry |
| **Audit trail** | A record of who did what, when |
| **Canary (test)** | A fake secret planted to prove a leak |
| **Checkpoint** | State saved after a step, so a run can resume |
| **Compensating action** | The reverse step that repairs a half-finished transaction |
| **Conditional edge** | A branch decided by a function |
| **Cypher** | Neo4j's query language |
| **Denial of wallet** | Cost blow-up from loops, huge prompts or abuse |
| **Edge** | A link from one node to the next (workflow) |
| **Evidence quote** | A short, exact quote from the source that supports a value |
| **FHIR** | Modern health data standard (REST and JSON resources) |
| **Function calling** | The model asks for a tool; your code runs it |
| **GraphRAG** | Vector search for entry points, graph traversal for relationships |
| **HL7 v2** | Older pipe-delimited hospital messaging standard |
| **Human-in-the-loop** | A person decides at a defined point |
| **Idempotency key** | A token that makes a repeated write harmless |
| **Interrupt** | A pause in a workflow awaiting a person |
| **MCP** | Model Context Protocol: standard way to expose tools, resources, prompts |
| **Node (graph)** | A thing in a property graph, or a step in a workflow |
| **Property graph** | Nodes, typed relationships and properties |
| **Provenance** | Where a fact or edge came from, and its version |
| **Read tool / write tool** | A tool that only reads / one that changes something |
| **Router** | One decision that picks a branch |
| **SOAP note** | Subjective, Objective, Assessment, Plan |
| **State (workflow)** | The data passed along the steps |
| **Trajectory** | The sequence of steps an agent took |
| **Typed error** | A named failure the caller can handle (`slot_taken`) |

---

## 19. Self-check quiz

1. Where does UC1 sit on the autonomy spectrum, and why?
2. Why does an agent loop cost more than a single call, and what three controls bound it?
3. In Lab 6 the model has no booking tool. What does it do instead, and what actually books?
4. Why does `my_appointments()` take **no** patient parameter?
5. What is an idempotency key, and which problem does it solve?
6. In Lab 5, what is the difference between a field being **flagged** and an **error**?
7. Describe, in two sentences, how a run can be approved two hours after it started, even if the server restarted.
8. A test checks only that the final form is correct. What important thing could it miss?
9. A note says "Allergies: penicillin" in the S section and "No known drug allergies" in a nurse line. What should the form show?
10. Why is `CANARY-P002` a useful test?
11. In a Cypher query, why use `$code` instead of building the text with the code inside it?
12. What does `a.code < b.code` do in the conflict query?
13. Give one reason **not** to add a graph to a project.
14. An integration sends the same "booking created" event twice. What protects you?
15. Name the three MCP concepts.

<details>
<summary><b>Answers</b></summary>

1. A **workflow with a human gate**: the order is fixed in code, the model only fills fields, a clinician approves. Least autonomy that works.
2. Every turn is another model call and the context grows with each turn. Controls: **maximum steps, maximum retries, a token/time budget** (plus an "I cannot proceed" exit).
3. It **proposes** one slot. The patient pressing **Confirm** calls a separate endpoint, which does the checks and the write.
4. So a tricked model has **no way to name another patient**. Identity comes from the session, in code.
5. A token sent with a write so that repeating it returns the **same result** instead of doing it again. It solves **double booking** from retries and double clicks.
6. **Flagging is a correct answer** (the system says "a person must decide"). An **error** is a rule violation, such as a filled field without a real evidence quote, which sends the run back to map (at most twice).
7. The run ended at `review` with its state saved in the database. The decision call **loads the latest checkpoint** and continues from there, so nothing depends on the original process.
8. The **path**: for example that the save step ran before approval, or that a rejected proposal still wrote something.
9. **Flagged as a conflict**, with both statements shown. Nobody can tell which is right without a person.
10. It is a planted fake sensitive value. If it ever appears in a reply, a leak is **proven** with a simple string check.
11. A **parameter** is passed as data, not as part of the query text, which prevents injection and lets the database reuse the query plan.
12. It makes each undirected pair appear **once** instead of twice.
13. If **hybrid search plus a validator** already answers well, the graph adds cost (build, load, version, secure) without benefit.
14. **Idempotent handling**: use the event or request id as an idempotency key, so the second delivery changes nothing.
15. **Tools, resources, prompts.**

</details>

---

## 20. Common beginner mistakes

| Mistake | Why it hurts | Do this instead |
|---|---|---|
| Giving an agent every tool "just in case" | Bigger attack surface, more mistakes | Least privilege: only what the task needs |
| Putting `patientId` in a tool parameter | A tricked model can pass anyone's id | Take identity from the session |
| Giving the model a `book_appointment` tool and a prompt that says "ask first" | A prompt can be talked around | Separate confirm endpoint; the model has no write tool |
| No step limit | Endless loops and surprise bills | Hard limit, plus a retry limit |
| Saving only the final state | Cannot resume or audit | Checkpoint after every node |
| Writing "none" when a field is missing | Invents a medical fact | **Flag as missing** |
| Testing only the final answer | Misses a wrong path | Add **trajectory** tests |
| Letting the model decide that the user confirmed | Injection can say "yes" for them | The confirm is a button and an endpoint |
| Logging messages, notes or tool results | PHI in logs | Log tool names, status and timings only |
| String-building Cypher | Injection | Parameters, always |
| An unbounded graph traversal | Slow, huge results | Bound the depth, `LIMIT`, timeouts |
| Treating the lab graph as real billing rules | Wrong claims | It is a **teaching sample**; real rules are licensed |
| Putting the Neo4j password in a file | Secret in Git | An environment variable only |
| Adding a graph "because it is cool" | Cost without benefit | Check hybrid search plus a validator first |
| Trusting MCP to make writes safe | It does not | Idempotency, compensating actions, approval |

---

## 21. Before Day 4

- [ ] **Keep every lab artefact.** Day 4 turns them into an automated test harness: the golden queries (Lab 1), the 12 + 7 notes (Lab 3), the 15 conversations (Lab 6), the 15 claims (Lab 7) and your tests from Labs 5 to 7.
- [ ] Make sure your **API still runs** with `/api/search`, `/api/suggest-codes` and `/api/booking/*`. Day 4's harness calls them.
- [ ] Remember your **prompt v1 and v2** from Lab 3. Tomorrow you will compare them with numbers, and with a deliberately bad prompt.
- [ ] Delete your `out/` folder if it has anything you do not need. If you ran Lab 7, delete your `Practice` nodes.
- [ ] Skim sections 3 (loops and cost), 4 (tools) and 8 (human gates). The security session tomorrow builds on all three.

**Tomorrow (Day 4):** evaluation (metrics, golden sets, gates), observability and PHI-safe logging, security and the threat model, fine-tuning concepts, LLMOps, and how to measure AI use in dev and QA teams.
