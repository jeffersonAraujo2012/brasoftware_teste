import "server-only";

import { apiRequest, jsonBody } from "@/shared/api/api-client";
import type { ListUsersParams, User, UserInput, UserPage } from "../types/user";

const BASE_PATH = "/api/users";

export function listUsers(params: ListUsersParams): Promise<UserPage> {
  const query = new URLSearchParams({
    page: String(params.page),
    pageSize: String(params.pageSize),
    sortBy: params.sortBy,
    sortDirection: params.sortDirection,
  });

  return apiRequest<UserPage>(`${BASE_PATH}?${query}`);
}

export function getUser(id: string): Promise<User> {
  return apiRequest<User>(`${BASE_PATH}/${encodeURIComponent(id)}`);
}

export function createUser(input: UserInput): Promise<User> {
  return apiRequest<User>(BASE_PATH, { method: "POST", ...jsonBody(input) });
}

export function updateUser(id: string, input: UserInput): Promise<User> {
  return apiRequest<User>(`${BASE_PATH}/${encodeURIComponent(id)}`, { method: "PUT", ...jsonBody(input) });
}

export function deleteUser(id: string): Promise<void> {
  return apiRequest<void>(`${BASE_PATH}/${encodeURIComponent(id)}`, { method: "DELETE" });
}
