import "server-only";

import { apiRequest } from "@/shared/api/api-client";
import { userPath } from "../shared/user.api";

export function deleteUser(id: string): Promise<void> {
  return apiRequest<void>(userPath(id), { method: "DELETE" });
}
