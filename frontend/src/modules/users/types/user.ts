// Mirrors the API contract in docs/especificacao-api.md.
export const USER_STATUSES = ["active", "inactive"] as const;
export type UserStatus = (typeof USER_STATUSES)[number];

export type User = {
  id: number;
  fullName: string;
  email: string;
  cpf: string;
  createdAt: string;
  status: UserStatus;
};

export type UserPage = {
  items: User[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
};

export const USER_SORT_FIELDS = ["fullName", "email", "cpf", "createdAt", "status"] as const;
export type UserSortField = (typeof USER_SORT_FIELDS)[number];
export type SortDirection = "asc" | "desc";

export type ListUsersParams = {
  page: number;
  pageSize: number;
  sortBy: UserSortField;
  sortDirection: SortDirection;
};

// Fields the user can edit; the API manages id and createdAt.
export type UserInput = {
  fullName: string;
  email: string;
  cpf: string;
  status: UserStatus;
};

export type UserField = keyof UserInput;
