import type { PaginatedResponse, SortDirection } from "@/shared/types/pagination";
import type { User, UserStatus } from "../shared/user.types";

// Mirrors the list endpoint of the API contract in docs/especificacao-api.md.
export const USER_SORT_FIELDS = ["fullName", "email", "cpf", "createdAt", "status"] as const;
export type UserSortField = (typeof USER_SORT_FIELDS)[number];

export const MAX_FILTER_TEXT_LENGTH = 100;
export const MAX_AI_TEXT_LENGTH = 200;

// Filters the list. Every field is optional and they combine with AND. Dates are yyyy-MM-dd days in Brasília time,
// the zone in which the table shows them; the API turns them into UTC.
export type UserFilter = {
  name?: string;
  email?: string;
  status?: UserStatus;
  createdFrom?: string;
  createdTo?: string;
};

export const USER_FILTER_FIELDS = ["name", "email", "status", "createdFrom", "createdTo"] as const satisfies readonly (keyof UserFilter)[];
export type UserFilterField = (typeof USER_FILTER_FIELDS)[number];

export type ListUsersParams = UserFilter & {
  page: number;
  pageSize: number;
  sortBy: UserSortField;
  sortDirection: SortDirection;
  // A question in natural language. When present, the API asks the AI for a filter that replaces the one above.
  aiText?: string;
};

// The filter the API applied, with null for the fields it did not use.
export type AppliedUserFilter = { [Field in UserFilterField]: NonNullable<UserFilter[Field]> | null };

export type UserPage = PaginatedResponse<User> & { filter: AppliedUserFilter };
