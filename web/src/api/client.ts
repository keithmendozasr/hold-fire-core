import * as z from 'zod';

const apiBase = '/api';

type Method = 'GET' | 'POST';

const problemSchema = z.object({
  title: z.string().optional(),
  code: z.string().optional(),
  state: z.string().nullable().optional(),
});

type Problem = z.infer<typeof problemSchema>;

// Only the fields the page reads: Zod drops the rest, so the API can add fields without breaking the page.
const schedulingSchema = z.object({
  schedulingId: z.guid(),
  scenarioId: z.guid(),
  releaseDate: z.iso.date(),
  done: z.boolean(),
  canStart: z.boolean(),
});

const librarySchema = z.object({
  currentCycle: schedulingSchema.nullable(),
  replaysOpen: z.boolean(),
  scenarios: z.array(z.object({
    scenarioId: z.guid(),
    title: z.string(),
    schedulings: z.array(schedulingSchema),
  })),
});

export type TraineeLibrary = z.infer<typeof librarySchema>;

const startedAttemptSchema = z.object({
  id: z.guid(),
  contextText: z.string(),
});

export type StartedAttempt = z.infer<typeof startedAttemptSchema>;

export type Decision = 'Shoot' | 'NoShoot';

export type NoDecisionReason =
  | 'SceneReading'
  | 'CueInterpretation'
  | 'Hesitation'
  | 'FearOfError'
  | 'Pace'
  | 'Distraction'
  | 'Other';

const readySchema = z.object({
  imageUrl: z.string(),
  displayTimeMs: z.int().positive(),
});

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

async function send(method: Method, path: string, body?: unknown)
{
  const response = await fetch(`${apiBase}${path}`, {
    method,
    credentials: 'same-origin',
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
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

async function request(method: Method, path: string, body?: unknown)
{
  await send(method, path, body);
}

async function requestParsed<Schema extends z.ZodType>(
  schema: Schema,
  method: Method,
  path: string,
  body?: unknown): Promise<z.infer<Schema>>
{
  const response = await send(method, path, body);
  const parsed = schema.safeParse(await response.json());

  if (!parsed.success)
  {
    throw new Error(`The API's response to ${method} ${path} was not in the expected form.`, { cause: parsed.error });
  }

  return parsed.data;
}

// A beacon outlives the page; keepalive fetch is the fallback when the browser refuses to queue one.
function reportLeft(url: string)
{
  if (!navigator.sendBeacon(url))
  {
    fetch(url, { method: 'POST', credentials: 'same-origin', keepalive: true }).catch(() => {});
  }
}

export function createApiClient()
{
  return {
    getLibrary: () => requestParsed(librarySchema, 'GET', '/library'),
    devSignIn: () => request('POST', '/dev/sign-in', {}),
    acknowledgeDisclaimer: () => request('POST', '/me/disclaimer'),
    startAttempt: (schedulingId: string) =>
      requestParsed(startedAttemptSchema, 'POST', `/schedulings/${schedulingId}/attempts`),
    ready: (attemptId: string) => requestParsed(readySchema, 'POST', `/attempts/${attemptId}/ready`),
    rendered: (attemptId: string) => request('POST', `/attempts/${attemptId}/rendered`),
    call: (attemptId: string, decision: Decision) => request('POST', `/attempts/${attemptId}/call`, { decision }),
    submitNoDecision: (attemptId: string, reason: NoDecisionReason, otherText: string | null) =>
      request('POST', `/attempts/${attemptId}/no-decision`, { reason, otherText }),
    submitReasoning: (attemptId: string, reasoning: string) =>
      request('POST', `/attempts/${attemptId}/reasoning`, { reasoning }),
    activity: (attemptId: string) => request('POST', `/attempts/${attemptId}/activity`),
    left: (attemptId: string) => reportLeft(`${apiBase}/attempts/${attemptId}/left`),
    imageSrc: (imageUrl: string) => `${apiBase}${imageUrl}`,
  };
}

export type ApiClient = ReturnType<typeof createApiClient>;
