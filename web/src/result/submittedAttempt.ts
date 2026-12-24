const storageKey = 'holdfire.submittedAttempt';

/**
 * Lets a trainee who closed the page during grading see the result when they come back, until PRD 0006's history does.
 * Storage can be blocked by the browser; the app then works the same but forgets the attempt when the page closes.
 */
export function rememberSubmittedAttempt(attemptId: string)
{
  try
  {
    localStorage.setItem(storageKey, attemptId);
  }
  catch
  {
    return;
  }
}

export function readSubmittedAttempt()
{
  try
  {
    return localStorage.getItem(storageKey);
  }
  catch
  {
    return null;
  }
}

export function forgetSubmittedAttempt()
{
  try
  {
    localStorage.removeItem(storageKey);
  }
  catch
  {
    return;
  }
}
