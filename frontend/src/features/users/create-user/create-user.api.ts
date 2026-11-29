import "server-only";

import { apiRequest, jsonBody } from "@/shared/api/api-client";
import { USERS_PATH } from "../shared/user.api";
import type { User, UserInput } from "../shared/user.types";

export function createUser(input: UserInput): Promise<User> {
  return apiRequest<User>(USERS_PATH, { method: "POST", ...jsonBody(input) });
}
