import { serverApiFetch } from "@/lib/api/server-fetch";

// Read the API on every request instead of prerendering the page at build time.
export const instant = false;

export default async function SpikePage() {
  const response = await serverApiFetch("/health/live");
  const body = await response.json();

  return (
    <main className="p-8 font-mono text-sm">
      <pre>{JSON.stringify(body, null, 2)}</pre>
    </main>
  );
}
