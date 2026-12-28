import { useState } from 'react';
import type { AttemptResult } from '../api/client.ts';
import { ApiError, outcomeUnknown } from '../api/http.ts';
import { useApi } from '../api/ApiContext.ts';
import { disclaimerText } from '../disclaimer.ts';
import GradingWait from './GradingWait.tsx';
import ResultView from './ResultView.tsx';
import ScreenHeading from './ScreenHeading.tsx';
import { useResultPolling } from './useResultPolling.ts';

const retryRefusals: Partial<Record<string, string>> = {
  GradingNotRetryable: 'This attempt is already graded, or is being graded now.',
  ConcurrentUpdate: 'The attempt changed while we asked for a grade. Try again.',
  GradingRetryLimitReached: 'You have used today\'s grading retries for this attempt.',
};

type ResultProps = {
  attemptId: string;
  waitingSince: number;

  /** How long after the submit the server may still not know the attempt, because the answer is on its way. */
  submitGraceMs: number;

  /** The attempt was never submitted, or is not this trainee's. */
  onMissing: () => void;
  onSignedOut: () => void;

  /** Settled is false while the trainee may still want to come back to the attempt: it is pending, or can be graded later. */
  onExit: (settled: boolean) => void;
};

export default function Result({ attemptId, waitingSince, submitGraceMs, onMissing, onSignedOut, onExit }: ResultProps)
{
  const api = useApi();
  const [result, setResult] = useState<AttemptResult | null>(null);
  const [since, setSince] = useState(waitingSince);
  const [retrying, setRetrying] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [notFoundYet, setNotFoundYet] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const waiting = retrying || result === null || result.gradingStatus === 'Pending';

  function handleFailure(failure: unknown)
  {
    if (failure instanceof ApiError && failure.status === 401)
    {
      onSignedOut();
    }
    else if (failure instanceof ApiError && failure.status === 404)
    {
      onMissing();
    }
    else
    {
      setError('Your result could not be loaded.');
    }
  }

  useResultPolling({
    attemptId,
    active: waiting && !retrying && error === null,
    since,
    submitGraceMs,
    onResult: (latest) =>
    {
      setNotFoundYet(false);
      setResult(latest);
    },
    onNoResultYet: setNotFoundYet,
    onFailed: handleFailure,
  });

  async function retry()
  {
    setSince(Date.now());
    setNotice(null);
    setRetrying(true);

    try
    {
      setResult(await api.retryGrading(attemptId));
    }
    catch (failure)
    {
      const refusal = failure instanceof ApiError && failure.code !== null ? retryRefusals[failure.code] : undefined;

      if (refusal === undefined && !outcomeUnknown(failure))
      {
        handleFailure(failure);
      }

      // What this page last knew may be out of date, so polling fetches it again.
      setNotice(refusal ?? null);
      setResult(null);
    }
    finally
    {
      setRetrying(false);
    }
  }

  function screen()
  {
    if (error !== null)
    {
      return (
        <section>
          <ScreenHeading>Something went wrong</ScreenHeading>
          <p role="alert" className="error">{error}</p>
          <div className="actions">
            <button type="button" className="button primary" onClick={() => setError(null)}>Try again</button>
            <button type="button" className="button" onClick={() => onExit(false)}>Back to the library</button>
          </div>
        </section>
      );
    }

    if (waiting)
    {
      return <GradingWait key={since} since={since} notFoundYet={notFoundYet} onLeave={() => onExit(false)} />;
    }

    return (
      <ResultView
        result={result}
        onRetry={retry}
        onExit={() => onExit(result.gradingStatus !== 'NotGraded')} />
    );
  }

  return (
    <>
      {notice && <p role="alert" className="error">{notice}</p>}
      {screen()}
      <p className="result-disclaimer">{disclaimerText}</p>
    </>
  );
}
