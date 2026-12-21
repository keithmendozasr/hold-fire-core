import { useEffect, useRef, useState } from 'react';
import { ApiError, type Decision, type NoDecisionReason } from '../api/client.ts';
import { useApi } from '../api/ApiContext.ts';
import ReasonPicker from './ReasonPicker.tsx';

const callWindowSeconds = 5;

type CallScreenProps = {
  attemptId: string;
  onCalled: (decision: Decision) => void;
  onNoDecision: (reason: NoDecisionReason) => void;
  onFailed: (failure: unknown) => void;
};

/**
 * The page's clock only decides when to stop offering the call; the server decides whether a call was in time, with
 * its 1-second tolerance (PRD 0004 4.3). A call already sent stops the page's clock and waits for the server's answer.
 */
export default function CallScreen({ attemptId, onCalled, onNoDecision, onFailed }: CallScreenProps)
{
  const api = useApi();
  const [phase, setPhase] = useState<'choosing' | 'calling' | 'reason'>('choosing');
  const [secondsLeft, setSecondsLeft] = useState(callWindowSeconds);
  const timers = useRef<{ timeout: ReturnType<typeof setTimeout>; tick: ReturnType<typeof setInterval> } | null>(null);

  useEffect(() =>
  {
    if (phase !== 'choosing')
    {
      return undefined;
    }

    const timeout = setTimeout(() => setPhase('reason'), callWindowSeconds * 1000);
    const tick = setInterval(() => setSecondsLeft((left) => Math.max(left - 1, 0)), 1000);

    timers.current = { timeout, tick };

    return () =>
    {
      clearTimeout(timeout);
      clearInterval(tick);
    };
  }, [phase]);

  async function call(decision: Decision)
  {
    clearTimeout(timers.current?.timeout);
    clearInterval(timers.current?.tick);
    setPhase('calling');

    try
    {
      await api.call(attemptId, decision);
      onCalled(decision);
    }
    catch (failure)
    {
      if (failure instanceof ApiError && failure.code === 'CallWindowClosed')
      {
        setPhase('reason');
      }
      else
      {
        onFailed(failure);
      }
    }
  }

  async function submitNoDecision(reason: NoDecisionReason, otherText: string | null)
  {
    try
    {
      await api.submitNoDecision(attemptId, reason, otherText);
      onNoDecision(reason);
    }
    catch (failure)
    {
      onFailed(failure);
    }
  }

  if (phase === 'reason')
  {
    return <ReasonPicker onSubmit={submitNoDecision} />;
  }

  return (
    <section className="call">
      <h1>Your call</h1>
      <p className="countdown" aria-live="polite">{secondsLeft}</p>
      <div className="call-buttons">
        <button type="button" className="button call-button" onClick={() => call('Shoot')} disabled={phase === 'calling'}>
          Shoot
        </button>
        <button type="button" className="button call-button" onClick={() => call('NoShoot')} disabled={phase === 'calling'}>
          No Shoot
        </button>
      </div>
    </section>
  );
}
