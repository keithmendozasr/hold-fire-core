import { useCallback, useState } from 'react';
import { gradingTimeoutMs, type StartedAttempt } from './api/client.ts';
import { ApiError } from './api/http.ts';
import { useApi } from './api/ApiContext.ts';
import { disclaimerText } from './disclaimer.ts';
import Result from './result/Result.tsx';
import ScreenHeading from './result/ScreenHeading.tsx';
import { forgetSubmittedAttempt, postponeSubmittedAttempt, readSubmittedAttempt } from './result/submittedAttempt.ts';
import Run from './run/Run.tsx';
import DevSignIn from './screens/DevSignIn.tsx';
import Disclaimer from './screens/Disclaimer.tsx';
import Library from './screens/Library.tsx';

const droppedSubmitGraceMs = 10_000;

type Screen =
  | { name: 'signIn' }
  | { name: 'library' }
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

export default function App()
{
  const api = useApi();
  const [screen, setScreen] = useState<Screen>(homeScreen);
  const showSignIn = useCallback(() => setScreen({ name: 'signIn' }), []);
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
        showSignIn();
      }
      else
      {
        throw failure;
      }
    }
  }, [api, showSignIn]);

  async function acknowledgeAndStart(schedulingId: string)
  {
    await api.acknowledgeDisclaimer();
    await startRun(schedulingId);
  }

  return (
    <>
      <header className="app">
        <div className="wrap">
          <span className="brand">
            <img src="/favicon.svg" alt="" />
            Hold Fire
          </span>
        </div>
      </header>
      <main className="wrap">
        {screen.name === 'signIn' && <DevSignIn onSignedIn={() => setScreen(homeScreen())} />}
        {screen.name === 'library' && <Library onSignedOut={showSignIn} onStart={startRun} />}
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
            onSignedOut={showSignIn}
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
      </main>
      {screen.name !== 'result' && (
        <footer className="app">
          <p className="wrap">{disclaimerText}</p>
        </footer>
      )}
    </>
  );
}
