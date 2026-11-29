// Shape of every paginated list returned by the API.
export type PaginatedResponse<T> = {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
};

export type SortDirection = "asc" | "desc";
