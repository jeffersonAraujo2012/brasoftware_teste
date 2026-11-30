import "server-only";

import { endCurrentSession, requireAccessToken } from "@/shared/auth/session";
import { ApiError, type ProblemDetails } from "./problem-details";

// Server-only on purpose: the browser never talks to the API directly, so the API address stays private,
// no CORS configuration is needed, and the access token never leaves this server.
function apiBaseUrl(): string {
  const baseUrl = process.env.API_BASE_URL;
  if (!baseUrl) {
    throw new Error("API_BASE_URL must be configured (see frontend/.env.example).");
  }

  return baseUrl.replace(/\/+$/, "");
}

// Every call carries the access token of the signed-in person; without a session, it goes to the login page.
export async function apiRequest<T>(path: string, init: RequestInit = {}): Promise<T> {
  const accessToken = await requireAccessToken();
  const response = await fetch(`${apiBaseUrl()}${path}`, {
    ...init,
    headers: { Accept: "application/json", Authorization: `Bearer ${accessToken}`, ...init.headers },
  });

  if (response.status === 401) {
    await endCurrentSession();
  }

  if (!response.ok) {
    throw new ApiError(response.status, await readProblem(response));
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export function jsonBody(body: unknown): RequestInit {
  return { body: JSON.stringify(body), headers: { "Content-Type": "application/json" } };
}

async function readProblem(response: Response): Promise<ProblemDetails | null> {
  const contentType = response.headers.get("content-type") ?? "";
  if (!contentType.includes("json")) {
    return null;
  }

  try {
    return (await response.json()) as ProblemDetails;
  } catch {
    return null;
  }
}
