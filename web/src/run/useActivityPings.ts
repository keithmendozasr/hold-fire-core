import { useEffect } from 'react';
import { ApiError } from '../api/client.ts';
import { useApi } from '../api/ApiContext.ts';

const pingIntervalMs = 30_000;

/** Keeps a trainee who is reading or writing from hitting the server's 5-minute inactivity limit (PRD 0004 6.1). */
export function useActivityPings(attemptId: string, active: boolean, onEnded: (failure: ApiError) => void)
{
  const api = useApi();

  useEffect(() =>
  {
    if (!active)
    {
      return undefined;
    }

    let lastPingAt = -Infinity;
    let stopped = false;

    function ping()
    {
      const now = Date.now();

      if (now - lastPingAt < pingIntervalMs)
      {
        return;
      }

      lastPingAt = now;
      api.activity(attemptId).catch((failure) =>
      {
        // The click on Submit sends a ping too, and its answer can arrive after the submit has ended the attempt.
        if (!stopped && failure instanceof ApiError && failure.code === 'AttemptEnded')
        {
          onEnded(failure);
        }
      });
    }

    const events = ['keydown', 'pointerdown', 'input', 'scroll'];

    for (const event of events)
    {
      document.addEventListener(event, ping, { passive: true, capture: true });
    }

    return () =>
    {
      stopped = true;

      for (const event of events)
      {
        document.removeEventListener(event, ping, { capture: true });
      }
    };
  }, [api, attemptId, active, onEnded]);
}
