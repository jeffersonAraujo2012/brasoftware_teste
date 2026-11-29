import type { SortDirection } from "@/shared/types/pagination";
import { USER_SORT_FIELDS, type ListUsersParams, type UserSortField } from "./list-users.types";

export const DEFAULT_LIST_PARAMS: ListUsersParams = {
  page: 1,
  pageSize: 10,
  sortBy: "createdAt",
  sortDirection: "desc",
};

type SearchParams = Record<string, string | string[] | undefined>;

// Invalid or missing query values fall back to the defaults, so a typed URL never breaks the list.
export function parseListParams(searchParams: SearchParams): ListUsersParams {
  const value = (name: string) => {
    const raw = searchParams[name];
    return Array.isArray(raw) ? raw[0] : raw;
  };

  const page = Number(value("page"));
  const sortBy = value("sortBy");
  const sortDirection = value("sortDirection");

  return {
    page: Number.isInteger(page) && page >= 1 ? page : DEFAULT_LIST_PARAMS.page,
    pageSize: DEFAULT_LIST_PARAMS.pageSize,
    sortBy: isSortField(sortBy) ? sortBy : DEFAULT_LIST_PARAMS.sortBy,
    sortDirection: sortDirection === "asc" || sortDirection === "desc" ? sortDirection : DEFAULT_LIST_PARAMS.sortDirection,
  };
}

export function listHref(params: ListUsersParams, changes: Partial<ListUsersParams> = {}): string {
  const next = { ...params, ...changes };
  const query = new URLSearchParams({
    page: String(next.page),
    sortBy: next.sortBy,
    sortDirection: next.sortDirection,
  });

  return `/users?${query}`;
}

export function toggledDirection(params: ListUsersParams, field: UserSortField): SortDirection {
  return params.sortBy === field && params.sortDirection === "asc" ? "desc" : "asc";
}

function isSortField(value: string | undefined): value is UserSortField {
  return (USER_SORT_FIELDS as readonly string[]).includes(value ?? "");
}
