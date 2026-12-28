import { useState } from 'react';
import { ApiError } from './api/http.ts';
import { passkeyFailureMessage } from './passkeys.ts';

type ActionOptions = {
  /** What to say for the API's error codes that this action expects. */
  messages?: Partial<Record<string, string>>;

  onSignedOut?: () => void;
};

function describe(failure: unknown, messages: ActionOptions['messages'])
{
  const expected = failure instanceof ApiError && failure.code !== null ? messages?.[failure.code] : undefined;

  if (expected !== undefined)
  {
    return expected;
  }

  if (failure instanceof ApiError && failure.status === 429)
  {
    return 'Too many tries. Wait a while, then try again.';
  }

  return passkeyFailureMessage(failure) ?? 'That did not work. Check your connection and try again.';
}

/** One button's work: whether it is running, and what to tell the user if it fails. */
export function useAction({ messages, onSignedOut }: ActionOptions = {})
{
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function run(action: () => Promise<void>)
  {
    setBusy(true);
    setError(null);

    try
    {
      await action();
    }
    catch (failure)
    {
      if (onSignedOut !== undefined && failure instanceof ApiError && failure.status === 401)
      {
        onSignedOut();
      }
      else
      {
        setError(describe(failure, messages));
      }
    }
    finally
    {
      setBusy(false);
    }
  }

  return { busy, error, run };
}
