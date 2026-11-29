import "server-only";

import { apiRequest } from "@/shared/api/api-client";
import { USERS_PATH } from "../shared/user.api";
import type { ListUsersParams, UserPage } from "./list-users.types";

export function listUsers(params: ListUsersParams): Promise<UserPage> {
  const query = new URLSearchParams({
    page: String(params.page),
    pageSize: String(params.pageSize),
    sortBy: params.sortBy,
    sortDirection: params.sortDirection,
  });

  return apiRequest<UserPage>(`${USERS_PATH}?${query}`);
}
