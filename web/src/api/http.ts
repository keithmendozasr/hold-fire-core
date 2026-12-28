import * as z from 'zod';

export const apiBase = '/api';

type Method = 'GET' | 'POST' | 'DELETE';

const problemSchema = z.object({
  title: z.string().optional(),
  code: z.string().optional(),
  state: z.string().nullable().optional(),
});

type Problem = z.infer<typeof problemSchema>;

export class ApiError extends Error
{
  readonly status: number;
  readonly code: string | null;
  readonly state: string | null;

  constructor(status: number, problem: Problem | null)
  {
    super(problem?.title ?? `Request failed with status ${status}.`);
    this.name = 'ApiError';
    this.status = status;
    this.code = problem?.code ?? null;
    this.state = problem?.state ?? null;
  }
}

/** True when the server may have acted on the request although no answer came back: a dropped connection, a timeout or a 5xx. */
export function outcomeUnknown(failure: unknown)
{
  return failure instanceof TypeError
    || failure instanceof DOMException
    || (failure instanceof ApiError && failure.status >= 500);
}

type SendOptions = {
  body?: unknown;
  timeoutMs?: number;

  /** Lets the browser finish sending after the page has closed. */
  keepalive?: boolean;
};

async function send(method: Method, path: string, { body, timeoutMs, keepalive }: SendOptions = {})
{
  const response = await fetch(`${apiBase}${path}`, {
    method,
    credentials: 'same-origin',
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
    keepalive,
    signal: timeoutMs === undefined ? undefined : AbortSignal.timeout(timeoutMs),
  });

  if (!response.ok)
  {
    const problem = response.headers.get('Content-Type')?.includes('json')
      ? problemSchema.safeParse(await response.json()).data ?? null
      : null;

    throw new ApiError(response.status, problem);
  }

  return response;
}

export async function request(method: Method, path: string, options?: SendOptions)
{
  await send(method, path, options);
}

export async function requestParsed<Schema extends z.ZodType>(
  schema: Schema,
  method: Method,
  path: string,
  options?: SendOptions): Promise<z.infer<Schema>>
{
  const response = await send(method, path, options);
  const parsed = schema.safeParse(await response.json());

  if (!parsed.success)
  {
    throw new Error(`The API's response to ${method} ${path} was not in the expected form.`, { cause: parsed.error });
  }

  return parsed.data;
}
