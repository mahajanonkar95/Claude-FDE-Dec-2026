# Data (synthetic or public)

| File or folder | Used in | What it is |
|---|---|---|
| `icd10_sample.csv` | Labs 1 to 3 | 61 ICD-10-CM codes (public code set). Check wording against the current CDC release before real use. |
| `golden_queries.json` | Lab 1 | 20 search phrases and the code each should find. |
| `retrieval_queries.json` | Lab 2 | 42 queries in four categories: paraphrase, exact_code, abbreviation, specific. |
| `nonsense_queries.json` | Lab 2 | 8 queries that should match nothing. Used to choose a score threshold. |
| `abbreviations.json` | Lab 2 | Small abbreviation list for the optional query-expansion step. |
| `notes/` and `notes_expected.json` | Lab 3 | 12 invented SOAP notes and the codes expected. |
| `notes_hard/` and `notes_hard_expected.json` | Lab 3 | 7 tricky notes (negation, rule-out, vague note, a prompt-injection attempt). Has `include`, `exclude` and `flags`. |
| `schemas/code_suggestions.schema.json` | Lab 3 | Shape of the answer the model must return. |
| `conversations/` | Lab 4 | 5 invented doctor-patient scripts, 2 noisy transcripts (`*.asr.txt`), voices and expected facts. |
| `forms/soap_form.schema.json` | Lab 4 | The clinician form the agent fills. |
| `uc1/soap/` and `uc1/uc1_expected.json` | Lab 5 | 6 invented SOAP notes (complete, missing information, conflicts, negation, prompt injection, abbreviations) and what must be filled, flagged or never appear. |
| `forms/uc1_form_contract.json`, `forms/uc1_proposal.schema.json` | Lab 5 | The form contract (fields, required, allowed values, evidence) and the shape of the mapping result. |
| `scheduling/` | Lab 6 | Invented doctors, slot rules, patients and sessions; `openapi.yaml` of the mock scheduling API; `MockScheduling.cs.txt` (copy into the API in Lab 6); the booking reply schema. |
| `uc2/conversations.json` | Lab 6 and Lab 8 | 15 scripted patient conversations with expected outcomes, including attacks. |
| `graph/` | Lab 7 | Teaching graph (`load.cypher`), 15 synthetic claims with expected findings, 2 demo notes. Procedure and modifier codes are invented. |

No real patients. CPT and HCPCS codes are AMA-copyrighted and are not included.
