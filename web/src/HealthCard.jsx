import { useCallback, useEffect, useState } from "react";

export default function HealthCard() {
  const [checks, setChecks] = useState([]);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);

  const load = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const response = await fetch("/api/health");
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      setChecks(await response.json());
    } catch (e) {
      setChecks([]);
      setError(`Could not reach the API: ${e.message}. Is Lab.Api running?`);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  return (
    <section style={{ border: "1px solid #ddd", borderRadius: 8, padding: 16 }}>
      <h2 style={{ marginTop: 0 }}>Environment health</h2>
      {loading && <p>Running checks…</p>}
      {error && <p role="alert">{error}</p>}
      {!loading && (
        <ul style={{ listStyle: "none", padding: 0 }}>
          {checks.map((c) => (
            <li key={c.name} style={{ marginBottom: 8 }}>
              <span
                style={{
                  display: "inline-block",
                  minWidth: 44,
                  textAlign: "center",
                  padding: "2px 8px",
                  marginRight: 8,
                  borderRadius: 12,
                  color: "white",
                  background: c.ok ? "#1a7f37" : "#cf222e",
                }}
              >
                {c.ok ? "OK" : "FAIL"}
              </span>
              <strong>{c.name}</strong> {c.detail}
            </li>
          ))}
        </ul>
      )}
      <button onClick={load} disabled={loading}>Run again</button>
    </section>
  );
}
