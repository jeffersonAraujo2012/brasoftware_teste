import "server-only";

import { apiRequest, jsonBody } from "@/shared/api/api-client";
import { userPath } from "../shared/user.api";
import type { User, UserInput } from "../shared/user.types";

export function updateUser(id: string, input: UserInput): Promise<User> {
  return apiRequest<User>(userPath(id), { method: "PUT", ...jsonBody(input) });
}
