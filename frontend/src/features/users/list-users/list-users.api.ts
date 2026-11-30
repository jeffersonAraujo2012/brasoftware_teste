import "server-only";

import { apiRequest } from "@/shared/api/api-client";
import { USERS_PATH } from "../shared/user.api";
import { USER_FILTER_FIELDS, type ListUsersParams, type UserPage } from "./list-users.types";

export function listUsers(params: ListUsersParams): Promise<UserPage> {
  const query = new URLSearchParams({
    page: String(params.page),
    pageSize: String(params.pageSize),
    sortBy: params.sortBy,
    sortDirection: params.sortDirection,
  });
  for (const field of [...USER_FILTER_FIELDS, "aiText"] as const) {
    const value = params[field];
    if (value) {
      query.set(field, value);
    }
  }

  return apiRequest<UserPage>(`${USERS_PATH}?${query}`);
}
