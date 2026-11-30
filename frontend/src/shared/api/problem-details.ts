// Error body returned by the API for every failure (RFC 9457, application/problem+json).
export type ProblemDetails = {
  type?: string;
  title?: string;
  status?: number;
  traceId?: string;
  // Present on validation failures (400): one list of messages per field.
  errors?: Record<string, string[]>;
  // Present on conflicts (409): the unique field that collided.
  field?: string;
  // Present when the AI could not turn a question into a filter (422): why, written by the AI, or null.
  reason?: string | null;
};

export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly problem: ProblemDetails | null,
  ) {
    super(problem?.title ?? `The API responded with status ${status}.`);
    this.name = "ApiError";
  }
}
