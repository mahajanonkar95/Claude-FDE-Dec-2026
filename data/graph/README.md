# data/graph

Teaching graph for Lab 7. **Synthetic procedures and modifiers** (`P-…`, `MOD-…`). ICD-10-CM codes come from `../icd10_sample.csv` (public).
This is NOT payer or CMS policy. Real edit rules come from licensed, versioned sources.

| File | What it is |
|---|---|
| `load.cypher` | One Cypher statement per line. The instructor has already loaded it into the shared Neo4j. You read it in Lab 7, Part 2. |
| `claims_sample.json` | 15 synthetic claim lines with the findings the graph must produce. |
| `notes/g-01.txt`, `g-02.txt` | Two notes where the model might suggest codes that conflict. |
| `expected_notes.json` | The conflicts to look for in those notes. |

Finding types: `DX_CONFLICT`, `MISSING_COMPANION`, `INVALID_MODIFIER`, `BUNDLED_NO_MODIFIER`, `UNSUPPORTED_PROCEDURE` (warning), `UNKNOWN_CODE`.
