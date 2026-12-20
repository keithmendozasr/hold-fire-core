import { useState } from 'react';
import { useApi } from '../api/ApiContext.ts';

/** Throwaway, like the API's dev-only sign-in it calls: removed when PRD 0002's sign-in lands. */
export default function DevSignIn({ onSignedIn }: { onSignedIn: () => void })
{
  const api = useApi();
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function signIn()
  {
    setBusy(true);
    setError(null);

    try
    {
      await api.devSignIn();
      onSignedIn();
    }
    catch
    {
      setError('Sign-in is only available in development.');
      setBusy(false);
    }
  }

  return (
    <section>
      <h1>Sign in</h1>
      <p className="muted">Development sign-in. Each sign-in creates a new trainee account.</p>
      <button type="button" className="button primary" onClick={signIn} disabled={busy}>
        Sign in as a new trainee
      </button>
      {error && <p role="alert" className="error">{error}</p>}
    </section>
  );
}
