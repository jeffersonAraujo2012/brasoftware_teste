import type { PaginatedResponse, SortDirection } from "@/shared/types/pagination";
import type { User } from "../shared/user.types";

// Mirrors the list endpoint of the API contract in docs/especificacao-api.md.
export type UserPage = PaginatedResponse<User>;

export const USER_SORT_FIELDS = ["fullName", "email", "cpf", "createdAt", "status"] as const;
export type UserSortField = (typeof USER_SORT_FIELDS)[number];

export type ListUsersParams = {
  page: number;
  pageSize: number;
  sortBy: UserSortField;
  sortDirection: SortDirection;
};
