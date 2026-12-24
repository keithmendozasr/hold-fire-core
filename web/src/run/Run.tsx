import { useCallback, useRef, useState } from 'react';
import { ApiError, type Decision, type NoDecisionReason, type StartedAttempt } from '../api/client.ts';
import { useApi } from '../api/ApiContext.ts';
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
  | { name: 'done' }
  | { name: 'ended'; message: string };

const finishedSteps = new Set<Step['name']>(['done', 'ended']);
const activeSteps = new Set<Step['name']>(['reading', 'reasoning']);

const messageOf = (failure: unknown) => failure instanceof Error ? failure.message : String(failure);

type RunProps = {
  attempt: StartedAttempt;
  onExit: () => void;
};

export default function Run({ attempt, onExit }: RunProps)
{
  const api = useApi();
  const [step, setStep] = useState<Step>({ name: 'reading' });
  const [busy, setBusy] = useState(false);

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

  const finish = useCallback(() =>
  {
    closed.current = true;
    setStep({ name: 'done' });
  }, []);

  const left = useCallback(() =>
  {
    closed.current = true;
    setStep({ name: 'ended', message: 'You left the page, so this attempt has ended.' });
  }, []);

  useLeaveReporting(attempt.id, !finishedSteps.has(step.name), left);
  useActivityPings(attempt.id, activeSteps.has(step.name), fail);

  async function submitNoDecision(reason: NoDecisionReason, otherText: string | null)
  {
    try
    {
      await api.submitNoDecision(attempt.id, reason, otherText);
      finish();
    }
    catch (failure)
    {
      fail(failure);
    }
  }

  async function submitReasoning(reasoning: string)
  {
    try
    {
      await api.submitReasoning(attempt.id, reasoning);
      finish();
    }
    catch (failure)
    {
      if (failure instanceof ApiError && failure.status === 400)
      {
        throw failure;
      }

      fail(failure);
    }
  }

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
          onNoDecision={submitNoDecision}
          onFailed={fail} />
      );

    case 'reasoning':
      return <Reasoning decision={step.decision} onSubmit={submitReasoning} />;

    case 'done':
      return (
        <section>
          <h1>Submitted</h1>
          <p>Your attempt is recorded.</p>
          <button type="button" className="button" onClick={onExit}>Back to the library</button>
        </section>
      );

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
