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

// Fields the user can edit; the API manages id and createdAt.
export type UserInput = {
  fullName: string;
  email: string;
  cpf: string;
  status: UserStatus;
};

export type UserField = keyof UserInput;
