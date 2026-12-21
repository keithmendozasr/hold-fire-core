import { useCallback, useState } from 'react';
import { ApiError, type StartedAttempt } from './api/client.ts';
import { useApi } from './api/ApiContext.ts';
import { disclaimerText } from './disclaimer.ts';
import Run from './run/Run.tsx';
import DevSignIn from './screens/DevSignIn.tsx';
import Disclaimer from './screens/Disclaimer.tsx';
import Library from './screens/Library.tsx';

type Screen =
  | { name: 'signIn' }
  | { name: 'library' }
  | { name: 'disclaimer'; schedulingId: string }
  | { name: 'run'; attempt: StartedAttempt };

export default function App()
{
  const api = useApi();
  const [screen, setScreen] = useState<Screen>({ name: 'library' });
  const showSignIn = useCallback(() => setScreen({ name: 'signIn' }), []);
  const showLibrary = useCallback(() => setScreen({ name: 'library' }), []);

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
        {screen.name === 'signIn' && <DevSignIn onSignedIn={showLibrary} />}
        {screen.name === 'library' && <Library onSignedOut={showSignIn} onStart={startRun} />}
        {screen.name === 'disclaimer' && (
          <Disclaimer onAcknowledge={() => acknowledgeAndStart(screen.schedulingId)} onBack={showLibrary} />
        )}
        {screen.name === 'run' && <Run key={screen.attempt.id} attempt={screen.attempt} onExit={showLibrary} />}
      </main>
      <footer className="app">
        <p className="wrap">{disclaimerText}</p>
      </footer>
    </>
  );
}
