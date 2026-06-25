import { useEffect, useState } from "react";

interface Health { status: string; appDb: boolean; auditDb: boolean; }

export default function App() {
  const [h, setH] = useState<Health | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    fetch("/api/health")
      .then((r) => r.json())
      .then(setH)
      .catch((e) => setError(String(e)));
  }, []);

  const s = (ok: boolean) => (ok ? "up" : "down");

  return (
    <main style={{ fontFamily: "system-ui, sans-serif", textAlign: "center", marginTop: "4rem" }}>
      <h1>AegisVault</h1>
      {error && <p style={{ color: "crimson" }}>Backend error: {error}</p>}
      {h && (
        <p>
          status: <b>{h.status}</b> &mdash; App DB: {s(h.appDb)}, Audit DB: {s(h.auditDb)}
        </p>
      )}
    </main>
  );
}
