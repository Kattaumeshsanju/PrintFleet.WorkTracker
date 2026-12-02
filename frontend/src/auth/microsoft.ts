import { api } from "../services/api";
import type { LoginResponse } from "../types";

export type MicrosoftLoginConfig = {
  enabled: boolean;
  tenantId: string;
  clientId: string;
};

const storageKey = "wt_ms_pkce";

type SavedLogin = {
  state: string;
  verifier: string;
  tenantId: string;
  clientId: string;
  redirectUri: string;
};

let inflight: Promise<LoginResponse | null> | null = null;
let inflightKey = "";

function base64Url(data: Uint8Array) {
  let binary = "";
  data.forEach((value) => { binary += String.fromCharCode(value); });
  return btoa(binary).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/g, "");
}

function randomUrlSafe(bytes: number) {
  const data = new Uint8Array(bytes);
  crypto.getRandomValues(data);
  return base64Url(data);
}

async function codeChallenge(verifier: string) {
  const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(verifier));
  return base64Url(new Uint8Array(digest));
}

export function redirectUri() {
  return `${window.location.origin}/login`;
}

export async function startMicrosoftLogin(config: MicrosoftLoginConfig) {
  if (!config.enabled || !config.tenantId || !config.clientId) {
    throw new Error(`Sign in with Microsoft is not connected yet. Register WorkTracker in Microsoft Entra as a single-page app, set the redirect URI to ${redirectUri()}, then set MicrosoftLogin:Enabled, TenantId, and ClientId.`);
  }
  const saved: SavedLogin = {
    state: randomUrlSafe(24),
    verifier: randomUrlSafe(48),
    tenantId: config.tenantId,
    clientId: config.clientId,
    redirectUri: redirectUri(),
  };
  sessionStorage.setItem(storageKey, JSON.stringify(saved));
  const params = new URLSearchParams({
    client_id: saved.clientId,
    response_type: "code",
    redirect_uri: saved.redirectUri,
    response_mode: "fragment",
    scope: "openid profile email",
    state: saved.state,
    nonce: randomUrlSafe(24),
    code_challenge: await codeChallenge(saved.verifier),
    code_challenge_method: "S256",
    prompt: "select_account",
  });
  window.location.assign(`https://login.microsoftonline.com/${saved.tenantId}/oauth2/v2.0/authorize?${params}`);
}

export function completeMicrosoftLogin() {
  const raw = window.location.hash.startsWith("#") ? window.location.hash.slice(1) : "";
  if (!raw) return Promise.resolve(null);
  const params = new URLSearchParams(raw);
  if (!params.has("code") && !params.has("error")) return Promise.resolve(null);
  const key = params.get("code") ?? params.get("error") ?? "";
  if (inflight && inflightKey === key) return inflight;
  inflightKey = key;
  inflight = exchange(params).finally(() => { inflight = null; });
  return inflight;
}

async function exchange(params: URLSearchParams): Promise<LoginResponse | null> {
  window.history.replaceState(null, "", `${window.location.pathname}${window.location.search}`);
  const error = params.get("error");
  if (error) {
    if (error === "access_denied") throw new Error("Microsoft sign-in was cancelled.");
    const description = params.get("error_description")?.replace(/\+/g, " ") ?? "Microsoft sign-in failed.";
    throw new Error(description.slice(0, 300));
  }

  const raw = sessionStorage.getItem(storageKey);
  sessionStorage.removeItem(storageKey);
  if (!raw) throw new Error("Microsoft sign-in expired. Choose Sign in with Microsoft again.");
  const saved = JSON.parse(raw) as SavedLogin;
  if (!saved.state || saved.state !== params.get("state")) throw new Error("Microsoft sign-in could not be verified. Try again.");
  const code = params.get("code");
  if (!code) throw new Error("Microsoft did not return a sign-in code.");

  const tokenResponse = await fetch(`https://login.microsoftonline.com/${saved.tenantId}/oauth2/v2.0/token`, {
    method: "POST",
    headers: { "Content-Type": "application/x-www-form-urlencoded" },
    body: new URLSearchParams({
      client_id: saved.clientId,
      grant_type: "authorization_code",
      code,
      redirect_uri: saved.redirectUri,
      code_verifier: saved.verifier,
      scope: "openid profile email",
    }),
  });
  const tokenBody = await tokenResponse.json().catch(() => ({})) as { id_token?: string; error_description?: string; error?: string };
  if (!tokenResponse.ok || !tokenBody.id_token) {
    const description = tokenBody.error_description ?? "Microsoft did not return a sign-in token.";
    if (description.includes("AADSTS9002327") || description.includes("AADSTS50011")) {
      throw new Error(`The Entra app must be a single-page application with redirect URI ${saved.redirectUri}.`);
    }
    throw new Error(description.slice(0, 300));
  }
  return api<LoginResponse>("/api/auth/microsoft", {
    method: "POST",
    body: JSON.stringify({ idToken: tokenBody.id_token }),
  });
}
