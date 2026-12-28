import { useCallback, useRef, useState } from 'react';
import type { Decision, StartedAttempt } from '../api/client.ts';
import { ApiError, outcomeUnknown } from '../api/http.ts';
import { useApi } from '../api/ApiContext.ts';
import GradingWait from '../result/GradingWait.tsx';
import { forgetSubmittedAttempt, rememberSubmittedAttempt } from '../result/submittedAttempt.ts';
import CallScreen from './CallScreen.tsx';
import ImageView from './ImageView.tsx';
import Reasoning from './Reasoning.tsx';
import { useActivityPings } from './useActivityPings.ts';
import { useLeaveReporting } from './useLeaveReporting.ts';

type Step =
  | { name: 'reading' }
  | { name: 'image'; imageUrl: string; displayTimeMs: number }
  | { name: 'call' }
  | { name: 'reasoning'; decision: Decision }
  | { name: 'ended'; message: string };

const activeSteps = new Set<Step['name']>(['reading', 'reasoning']);

const messageOf = (failure: unknown) => failure instanceof Error ? failure.message : String(failure);

type RunProps = {
  attempt: StartedAttempt;
  onSubmitted: (attemptId: string, submittedAt: number) => void;
  onExit: () => void;
};

export default function Run({ attempt, onSubmitted, onExit }: RunProps)
{
  const api = useApi();
  const [step, setStep] = useState<Step>({ name: 'reading' });
  const [busy, setBusy] = useState(false);
  const [submittedAt, setSubmittedAt] = useState<number | null>(null);

  const closed = useRef(false);

  // Without the report the attempt stays running, and restarting the scenario is refused until the inactivity limit.
  const fail = useCallback((failure: unknown) =>
  {
    const serverEndedIt = failure instanceof ApiError && failure.code === 'AttemptEnded';

    if (!closed.current && !serverEndedIt)
    {
      api.left(attempt.id);
    }

    closed.current = true;
    setStep({ name: 'ended', message: messageOf(failure) });
  }, [api, attempt.id]);

  const hideImage = useCallback(() => setStep({ name: 'call' }), []);

  const left = useCallback(() =>
  {
    closed.current = true;
    setStep({ name: 'ended', message: 'You left the page, so this attempt has ended.' });
  }, []);

  useLeaveReporting(attempt.id, step.name !== 'ended' && submittedAt === null, left);
  useActivityPings(attempt.id, activeSteps.has(step.name) && submittedAt === null, fail);

  /** Once an answer is on its way, leaving no longer ends the attempt: it is graded all the same (PRD 0005 7.3). */
  const submit = useCallback(async (send: () => Promise<void>) =>
  {
    const sentAt = Date.now();

    setSubmittedAt(sentAt);
    rememberSubmittedAttempt({ attemptId: attempt.id, submittedAt: sentAt });

    try
    {
      await send();
      onSubmitted(attempt.id, sentAt);
    }
    catch (failure)
    {
      if (outcomeUnknown(failure))
      {
        onSubmitted(attempt.id, sentAt);

        return;
      }

      forgetSubmittedAttempt(attempt.id);
      setSubmittedAt(null);

      if (failure instanceof ApiError && failure.status === 400)
      {
        throw failure;
      }

      fail(failure);
    }
  }, [attempt.id, fail, onSubmitted]);

  async function ready()
  {
    setBusy(true);

    try
    {
      const { imageUrl, displayTimeMs } = await api.ready(attempt.id);

      setStep({ name: 'image', imageUrl, displayTimeMs });
    }
    catch (failure)
    {
      fail(failure);
    }
  }

  function screen()
  {
    switch (step.name)
    {
      case 'reading':
        return (
          <section>
            <h1>The situation</h1>
            <p className="context-text">{attempt.contextText}</p>
            <p className="muted">When you tap Ready, the scene is shown once, briefly. Then you have 5 seconds to make your call.</p>
            <button type="button" className="button primary" onClick={ready} disabled={busy}>
              Ready
            </button>
          </section>
        );

      case 'image':
        return (
          <ImageView
            attemptId={attempt.id}
            imageUrl={step.imageUrl}
            displayTimeMs={step.displayTimeMs}
            onHidden={hideImage}
            onFailed={fail} />
        );

      case 'call':
        return (
          <CallScreen
            attemptId={attempt.id}
            onCalled={(decision) => setStep({ name: 'reasoning', decision })}
            onNoDecision={(reason, otherText) => submit(() => api.submitNoDecision(attempt.id, reason, otherText))}
            onFailed={fail} />
        );

      case 'reasoning':
        return <Reasoning decision={step.decision} onSubmit={(reasoning) => submit(() => api.submitReasoning(attempt.id, reasoning))} />;

      case 'ended':
        return (
          <section>
            <h1>This attempt has ended</h1>
            <p role="alert">{step.message}</p>
            <button type="button" className="button" onClick={onExit}>Back to the library</button>
          </section>
        );

      default:
        return null;
    }
  }

  // The form stays mounted while the answer is sent, so a refusal shows it again with the text still in it.
  return (
    <>
      {submittedAt !== null && <GradingWait since={submittedAt} />}
      <div hidden={submittedAt !== null}>{screen()}</div>
    </>
  );
}
