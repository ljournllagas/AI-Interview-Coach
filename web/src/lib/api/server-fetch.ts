import { getCloudflareContext } from "@opennextjs/cloudflare";
import { headers } from "next/headers";

const devApiOrigin = "http://localhost:5080";
const containerRequestOrigin = "https://api.internal";

type ContainerNamespace = {
  getByName(name: string): { fetch(request: Request): Promise<Response> };
};

type CloudflareEnv = { API: ContainerNamespace };

/**
 * Calls the API from a Server Component or route handler, forwarding the browser's
 * cookie and Cloudflare client IP. In production the request goes to the API container;
 * in development it goes to the local API port.
 */
export async function serverApiFetch(path: string, init?: RequestInit): Promise<Response> {
  const incoming = await headers();
  const forwarded = new Headers(init?.headers);

  const cookie = incoming.get("cookie");
  if (cookie) forwarded.set("cookie", cookie);

  const clientIp = incoming.get("cf-connecting-ip");
  if (clientIp) forwarded.set("cf-connecting-ip", clientIp);

  const requestInit: RequestInit = { ...init, headers: forwarded };

  let env: CloudflareEnv | undefined;
  try {
    env = getCloudflareContext().env as CloudflareEnv;
  } catch {
    // No Cloudflare context: `next dev` on Node.
  }

  if (env?.API) {
    // shortcut: call the binding directly instead of @cloudflare/containers' getContainer,
    // which imports cloudflare:workers and cannot run in the Node-based next build.
    return env.API.getByName("singleton").fetch(
      new Request(`${containerRequestOrigin}${path}`, requestInit),
    );
  }

  return fetch(`${devApiOrigin}${path}`, requestInit);
}
