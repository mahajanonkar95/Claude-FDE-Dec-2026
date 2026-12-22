# eval/

| File | What it is |
|---|---|
| `thresholds.json` | **Example** acceptance thresholds. In a real project the customer and QA agree these before the build. Do not loosen them to make a run pass. |
| `promptfooconfig.yaml` | Promptfoo comparison of prompt v1 (port 5080) and v2 (port 5081) with injection cases. Run: `npx promptfoo@0.128.0 eval -c eval/promptfooconfig.yaml` |
| `datasets.json` | Created in Lab 8: dataset files with SHA-256 hashes. |
| `baseline.json` | Created in Lab 8: the results of the last good, reviewed run. |
| `recorded/` | Created in Lab 8: recorded API answers (synthetic) used by replay mode. |
| `EVIDENCE.md` | Created in Lab 8: your evidence pack. |

The pipeline file is `azure-pipelines.yml` in the repository root.
