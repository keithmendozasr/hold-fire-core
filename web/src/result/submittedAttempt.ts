import * as z from 'zod';

const storageKey = 'holdfire.submittedAttempts';

const submittedAttemptsSchema = z.array(z.object({
  attemptId: z.string(),
  submittedAt: z.number(),
}));

export type SubmittedAttempt = z.infer<typeof submittedAttemptsSchema>[number];

function readAll(): SubmittedAttempt[]
{
  try
  {
    return submittedAttemptsSchema.parse(JSON.parse(localStorage.getItem(storageKey) ?? '[]'));
  }
  catch
  {
    return [];
  }
}

function writeAll(attempts: SubmittedAttempt[])
{
  try
  {
    localStorage.setItem(storageKey, JSON.stringify(attempts));
  }
  catch
  {
    return;
  }
}

const others = (attemptId: string) => readAll().filter((attempt) => attempt.attemptId !== attemptId);

/**
 * Lets a trainee who closed the page during grading see the result when they come back, until PRD 0006's history does.
 * Storage can be blocked by the browser; the app then works the same but forgets the attempt when the page closes.
 */
export const rememberSubmittedAttempt = (attempt: SubmittedAttempt) => writeAll([...others(attempt.attemptId), attempt]);

/** The one to show when the app opens: the latest, except that a postponed attempt waits behind the others. */
export const readSubmittedAttempt = () => readAll().at(-1) ?? null;

export function postponeSubmittedAttempt(attemptId: string)
{
  const postponed = readAll().filter((attempt) => attempt.attemptId === attemptId);

  writeAll([...postponed, ...others(attemptId)]);
}

export const forgetSubmittedAttempt = (attemptId: string) => writeAll(others(attemptId));
