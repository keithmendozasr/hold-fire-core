import { useEffect, useEffectEvent } from 'react';
import type { AttemptResult } from '../api/client.ts';
import { ApiError, outcomeUnknown } from '../api/http.ts';
import { useApi } from '../api/ApiContext.ts';
import { slowGradingMs } from './GradingWait.tsx';

const pollIntervalMs = 2_000;
const slowPollIntervalMs = 10_000;

type ResultPolling = {
  attemptId: string;
  active: boolean;
  since: number;
  submitGraceMs: number;
  onResult: (result: AttemptResult) => void;

  /** The last request gave no result, and another follows. */
  onNoResultYet: (notFound: boolean) => void;
  onFailed: (failure: unknown) => void;
};

/** Asks for the result until it is no longer pending. The next request waits for the last one, so they never overlap. */
export function useResultPolling({ attemptId, active, since, submitGraceMs, onResult, onNoResultYet, onFailed }: ResultPolling)
{
  const api = useApi();
  const handleResult = useEffectEvent(onResult);
  const handleNoResultYet = useEffectEvent(onNoResultYet);
  const handleFailure = useEffectEvent(onFailed);

  useEffect(() =>
  {
    if (!active)
    {
      return undefined;
    }

    let stopped = false;
    let timer: ReturnType<typeof setTimeout> | undefined;

    function checkAgain()
    {
      timer = setTimeout(check, Date.now() - since < slowGradingMs ? pollIntervalMs : slowPollIntervalMs);
    }

    async function check()
    {
      try
      {
        const result = await api.getResult(attemptId);

        if (stopped)
        {
          return;
        }

        handleResult(result);

        if (result.gradingStatus === 'Pending')
        {
          checkAgain();
        }
      }
      catch (failure)
      {
        if (stopped)
        {
          return;
        }

        const maybeNotStoredYet = failure instanceof ApiError && failure.status === 404 && Date.now() - since < submitGraceMs;

        if (outcomeUnknown(failure) || maybeNotStoredYet)
        {
          handleNoResultYet(maybeNotStoredYet);
          checkAgain();
        }
        else
        {
          handleFailure(failure);
        }
      }
    }

    check();

    return () =>
    {
      stopped = true;
      clearTimeout(timer);
    };
  }, [api, attemptId, active, since, submitGraceMs]);
}
