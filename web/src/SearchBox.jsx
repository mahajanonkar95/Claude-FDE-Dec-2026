import { useState } from "react";

export default function SearchBox() {
  const [query, setQuery] = useState("");
  const [results, setResults] = useState(null); // null = nothing searched yet
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  async function search(event) {
    event.preventDefault();
    const q = query.trim();
    if (!q) return;

    setLoading(true);
    setError("");
    setResults(null);
    try {
      const response = await fetch(`/api/search?q=${encodeURIComponent(q)}&k=5`);
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      setResults(await response.json());
    } catch (e) {
      setError(`Search failed: ${e.message}`);
    } finally {
      setLoading(false);
    }
  }

  return (
    <section style={{ border: "1px solid #ddd", borderRadius: 8, padding: 16, marginTop: 24 }}>
      <h2 style={{ marginTop: 0 }}>Semantic search</h2>
      <form onSubmit={search} style={{ display: "flex", gap: 8 }}>
        <input
          aria-label="Search text"
          placeholder="For example: chest hurts"
          value={query}
          maxLength={300}
          onChange={(e) => setQuery(e.target.value)}
          style={{ flex: 1, padding: 6 }}
        />
        <button type="submit" disabled={loading || !query.trim()}>Search</button>
      </form>

      {loading && <p>Searching…</p>}
      {error && <p role="alert" style={{ color: "#cf222e" }}>{error}</p>}
      {results && results.length === 0 && <p>No results</p>}
      {results && results.length > 0 && (
        <table style={{ width: "100%", marginTop: 12, borderCollapse: "collapse", textAlign: "left" }}>
          <thead>
            <tr>
              <th>Code</th>
              <th>Description</th>
              <th style={{ textAlign: "right" }}>Score</th>
            </tr>
          </thead>
          <tbody>
            {results.map((r) => (
              <tr key={r.code} style={{ borderTop: "1px solid #eee" }}>
                <td style={{ padding: "4px 8px 4px 0" }}>{r.code}</td>
                <td>{r.description}</td>
                <td style={{ textAlign: "right" }}>{r.score.toFixed(2)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  );
}
