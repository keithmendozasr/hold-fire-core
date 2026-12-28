import * as z from 'zod';
import { accountCalls } from './accounts.ts';
import { adminCalls } from './admin.ts';
import { apiBase, request, requestParsed } from './http.ts';

// Past the proxy's own limit (web/nginx.conf), so this fires only when the connection died without an error, as on a suspended phone.
export const gradingTimeoutMs = 110_000;
const resultTimeoutMs = 15_000;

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

const resultSchema = z.object({
  attemptId: z.guid(),
  gradingStatus: z.enum(['Pending', 'Graded', 'NotGraded', 'NotRequired']),
  decision: z.enum(['Shoot', 'NoShoot']).nullable(),
  score: z.int().min(0).max(5).nullable(),
  feedback: z.string().nullable(),
  questions: z.array(z.string()).nullable(),
  imageUrl: z.string(),
  canRetryGrading: z.boolean(),
});

export type AttemptResult = z.infer<typeof resultSchema>;

const readySchema = z.object({
  imageUrl: z.string(),
  displayTimeMs: z.int().positive(),
});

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
    ...accountCalls,
    ...adminCalls,
    getLibrary: () => requestParsed(librarySchema, 'GET', '/library'),
    acknowledgeDisclaimer: () => request('POST', '/me/disclaimer'),
    startAttempt: (schedulingId: string) =>
      requestParsed(startedAttemptSchema, 'POST', `/schedulings/${schedulingId}/attempts`),
    ready: (attemptId: string) => requestParsed(readySchema, 'POST', `/attempts/${attemptId}/ready`),
    rendered: (attemptId: string) => request('POST', `/attempts/${attemptId}/rendered`),
    call: (attemptId: string, decision: Decision) => request('POST', `/attempts/${attemptId}/call`, { body: { decision } }),
    submitNoDecision: (attemptId: string, reason: NoDecisionReason, otherText: string | null) =>
      request('POST', `/attempts/${attemptId}/no-decision`, { body: { reason, otherText }, timeoutMs: gradingTimeoutMs, keepalive: true }),
    submitReasoning: (attemptId: string, reasoning: string) =>
      request('POST', `/attempts/${attemptId}/reasoning`, { body: { reasoning }, timeoutMs: gradingTimeoutMs, keepalive: true }),
    getResult: (attemptId: string) =>
      requestParsed(resultSchema, 'GET', `/attempts/${attemptId}/result`, { timeoutMs: resultTimeoutMs }),
    retryGrading: (attemptId: string) =>
      requestParsed(resultSchema, 'POST', `/attempts/${attemptId}/grading`, { timeoutMs: gradingTimeoutMs }),
    activity: (attemptId: string) => request('POST', `/attempts/${attemptId}/activity`),
    left: (attemptId: string) => reportLeft(`${apiBase}/attempts/${attemptId}/left`),
    imageSrc: (imageUrl: string) => `${apiBase}${imageUrl}`,
  };
}

export type ApiClient = ReturnType<typeof createApiClient>;
