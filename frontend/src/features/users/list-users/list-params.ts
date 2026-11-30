import type { SortDirection } from "@/shared/types/pagination";
import { USER_STATUSES, type UserStatus } from "../shared/user.types";
import {
  MAX_AI_TEXT_LENGTH,
  MAX_FILTER_TEXT_LENGTH,
  USER_FILTER_FIELDS,
  USER_SORT_FIELDS,
  type AppliedUserFilter,
  type ListUsersParams,
  type UserFilter,
  type UserSortField,
} from "./list-users.types";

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
  const status = value("status");

  return {
    page: Number.isInteger(page) && page >= 1 ? page : DEFAULT_LIST_PARAMS.page,
    pageSize: DEFAULT_LIST_PARAMS.pageSize,
    sortBy: isSortField(sortBy) ? sortBy : DEFAULT_LIST_PARAMS.sortBy,
    sortDirection: sortDirection === "asc" || sortDirection === "desc" ? sortDirection : DEFAULT_LIST_PARAMS.sortDirection,
    name: text(value("name"), MAX_FILTER_TEXT_LENGTH),
    email: text(value("email"), MAX_FILTER_TEXT_LENGTH),
    status: isStatus(status) ? status : undefined,
    createdFrom: date(value("createdFrom")),
    createdTo: date(value("createdTo")),
    aiText: text(value("aiText"), MAX_AI_TEXT_LENGTH),
  };
}

// Builds the list URL. Fields set to undefined in `changes` are removed, and empty values are left out.
export function listHref(params: ListUsersParams, changes: Partial<ListUsersParams> = {}): string {
  const next = { ...params, ...changes };
  const query = new URLSearchParams({
    page: String(next.page),
    sortBy: next.sortBy,
    sortDirection: next.sortDirection,
  });
  for (const field of [...USER_FILTER_FIELDS, "aiText"] as const) {
    const fieldValue = next[field];
    if (fieldValue) {
      query.set(field, fieldValue);
    }
  }

  return `/users?${query}`;
}

// Replaces the filter (and drops the AI question), keeping paging and sorting.
export function withFilter(params: ListUsersParams, filter: UserFilter): ListUsersParams {
  return {
    page: params.page,
    pageSize: params.pageSize,
    sortBy: params.sortBy,
    sortDirection: params.sortDirection,
    ...filter,
  };
}

export function filterFromApplied(applied: AppliedUserFilter): UserFilter {
  const filter: UserFilter = {};
  if (applied.name) filter.name = applied.name;
  if (applied.email) filter.email = applied.email;
  if (applied.status) filter.status = applied.status;
  if (applied.createdFrom) filter.createdFrom = applied.createdFrom;
  if (applied.createdTo) filter.createdTo = applied.createdTo;
  return filter;
}

export function hasFilter(filter: UserFilter): boolean {
  return USER_FILTER_FIELDS.some((field) => filter[field] !== undefined);
}

export function toggledDirection(params: ListUsersParams, field: UserSortField): SortDirection {
  return params.sortBy === field && params.sortDirection === "asc" ? "desc" : "asc";
}

function isSortField(value: string | undefined): value is UserSortField {
  return (USER_SORT_FIELDS as readonly string[]).includes(value ?? "");
}

function isStatus(value: string | undefined): value is UserStatus {
  return (USER_STATUSES as readonly string[]).includes(value ?? "");
}

function text(value: string | undefined, maxLength: number): string | undefined {
  const trimmed = value?.trim();
  return trimmed && trimmed.length <= maxLength ? trimmed : undefined;
}

// Accepts only real calendar days written as yyyy-MM-dd, the format of <input type="date"> and of the API.
function date(value: string | undefined): string | undefined {
  if (!value || !/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return undefined;
  }

  const parsed = new Date(`${value}T00:00:00Z`);
  return !Number.isNaN(parsed.getTime()) && parsed.toISOString().startsWith(value) ? value : undefined;
}
