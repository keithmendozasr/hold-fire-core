import { useCallback, useState } from 'react';
import { disclaimerText } from './disclaimer.ts';
import DevSignIn from './screens/DevSignIn.tsx';
import Library from './screens/Library.tsx';

type Screen =
  | { name: 'signIn' }
  | { name: 'library' }
  | { name: 'run'; schedulingId: string };

export default function App()
{
  const [screen, setScreen] = useState<Screen>({ name: 'library' });
  const showSignIn = useCallback(() => setScreen({ name: 'signIn' }), []);
  const showLibrary = useCallback(() => setScreen({ name: 'library' }), []);
  const startRun = useCallback((schedulingId: string) => setScreen({ name: 'run', schedulingId }), []);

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
      </main>
      <footer className="app">
        <p className="wrap">{disclaimerText}</p>
      </footer>
    </>
  );
}
