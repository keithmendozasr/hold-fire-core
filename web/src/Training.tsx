import { useCallback, useState } from 'react';
import Settings from './account/Settings.tsx';
import SignOutButton from './account/SignOutButton.tsx';
import type { Session } from './api/accounts.ts';
import { gradingTimeoutMs, type StartedAttempt } from './api/client.ts';
import { ApiError } from './api/http.ts';
import { useApi } from './api/ApiContext.ts';
import Page from './Page.tsx';
import Result from './result/Result.tsx';
import ScreenHeading from './result/ScreenHeading.tsx';
import { forgetSubmittedAttempt, postponeSubmittedAttempt, readSubmittedAttempt } from './result/submittedAttempt.ts';
import Run from './run/Run.tsx';
import Disclaimer from './screens/Disclaimer.tsx';
import Library from './screens/Library.tsx';

const droppedSubmitGraceMs = 10_000;

type Screen =
  | { name: 'library' }
  | { name: 'settings' }
  | { name: 'disclaimer'; schedulingId: string }
  | { name: 'run'; attempt: StartedAttempt }
  | { name: 'result'; attemptId: string; waitingSince: number; restored: boolean }
  | { name: 'notReceived'; restored: boolean };

function homeScreen(): Screen
{
  const submitted = readSubmittedAttempt();

  return submitted === null
    ? { name: 'library' }
    : { name: 'result', attemptId: submitted.attemptId, waitingSince: submitted.submittedAt, restored: true };
}

type TrainingProps = {
  session: Session;
  onSignedOut: () => void;
};

/** Everything a trainee does once signed in. */
export default function Training({ session, onSignedOut }: TrainingProps)
{
  const api = useApi();
  const [screen, setScreen] = useState<Screen>(homeScreen);
  const showLibrary = useCallback(() => setScreen({ name: 'library' }), []);

  function handleMissing(attemptId: string, restored: boolean)
  {
    forgetSubmittedAttempt(attemptId);

    // The attempt may still be running on the server, which would refuse a new start until the inactivity limit.
    api.left(attemptId);
    setScreen({ name: 'notReceived', restored });
  }

  function leaveResult(attemptId: string, settled: boolean)
  {
    if (settled)
    {
      forgetSubmittedAttempt(attemptId);
    }
    else
    {
      postponeSubmittedAttempt(attemptId);
    }

    showLibrary();
  }

  // Started from a click, never from an effect: StrictMode runs effects twice, and a second start is refused as AttemptAlreadyRunning.
  const startRun = useCallback(async (schedulingId: string) =>
  {
    try
    {
      const attempt = await api.startAttempt(schedulingId);

      setScreen({ name: 'run', attempt });
    }
    catch (failure)
    {
      if (failure instanceof ApiError && failure.code === 'DisclaimerNotAcknowledged')
      {
        setScreen({ name: 'disclaimer', schedulingId });
      }
      else if (failure instanceof ApiError && failure.status === 401)
      {
        onSignedOut();
      }
      else
      {
        throw failure;
      }
    }
  }, [api, onSignedOut]);

  async function acknowledgeAndStart(schedulingId: string)
  {
    await api.acknowledgeDisclaimer();
    await startRun(schedulingId);
  }

  // Leaving a run ends the attempt, and leaving a result has its own steps (leaveResult), so neither has other ways out.
  const nav = screen.name === 'run' || screen.name === 'result' ? null : (
    <nav aria-label="Account">
      <button type="button" className="nav-item" aria-current={screen.name === 'library' ? 'page' : undefined} onClick={showLibrary}>
        Library
      </button>
      <button
        type="button"
        className="nav-item"
        aria-current={screen.name === 'settings' ? 'page' : undefined}
        onClick={() => setScreen({ name: 'settings' })}>
        Settings
      </button>
      <SignOutButton onSignedOut={onSignedOut} />
    </nav>
  );

  return (
    <Page nav={nav} showDisclaimer={screen.name !== 'result'}>
      {screen.name === 'library' && <Library onSignedOut={onSignedOut} onStart={startRun} />}
      {screen.name === 'settings' && <Settings session={session} onSignedOut={onSignedOut} />}
      {screen.name === 'disclaimer' && (
        <Disclaimer onAcknowledge={() => acknowledgeAndStart(screen.schedulingId)} onBack={showLibrary} />
      )}
      {screen.name === 'run' && (
        <Run
          key={screen.attempt.id}
          attempt={screen.attempt}
          onSubmitted={(attemptId, submittedAt) =>
            setScreen({ name: 'result', attemptId, waitingSince: submittedAt, restored: false })}
          onExit={showLibrary} />
      )}
      {screen.name === 'result' && (
        <Result
          key={screen.attemptId}
          attemptId={screen.attemptId}
          waitingSince={screen.waitingSince}
          submitGraceMs={screen.restored ? gradingTimeoutMs : droppedSubmitGraceMs}
          onMissing={() => handleMissing(screen.attemptId, screen.restored)}
          onSignedOut={onSignedOut}
          onExit={(settled) => leaveResult(screen.attemptId, settled)} />
      )}
      {screen.name === 'notReceived' && (
        <section>
          <ScreenHeading>Your answer was not received</ScreenHeading>
          <p role="alert">
            {screen.restored
              ? 'We could not find the last answer sent from this browser. It may not have reached us, or it may belong to another account.'
              : 'The connection dropped before your answer reached us, so this attempt was not graded.'}
          </p>
          <button type="button" className="button" onClick={showLibrary}>Back to the library</button>
        </section>
      )}
    </Page>
  );
}
