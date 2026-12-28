import { useState, type SubmitEvent } from 'react';
import { useApi } from '../api/ApiContext.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import { useAction } from '../useAction.ts';

/** The answer is worded the same for every address, as the API's is (PRD 0002 13.6). */
export default function LinkRequest()
{
  const api = useApi();
  const request = useAction();
  const [email, setEmail] = useState('');
  const [askedFor, setAskedFor] = useState<string | null>(null);

  function submit(event: SubmitEvent)
  {
    event.preventDefault();
    request.run(async () =>
    {
      await api.requestSignInLink(email);
      setAskedFor(email);
    });
  }

  if (askedFor !== null)
  {
    return (
      <div role="status">
        <p>If <strong>{askedFor}</strong> has an account, an email is on its way. Open the newest one, since each new email cancels the one before.</p>
        <button type="button" className="button" onClick={() => setAskedFor(null)}>Use another address or ask again</button>
      </div>
    );
  }

  return (
    <form onSubmit={submit}>
      <div className="field">
        <label htmlFor="email">Email address</label>
        <input
          id="email"
          type="email"
          autoComplete="email"
          required
          value={email}
          onChange={(event) => setEmail(event.target.value)} />
      </div>
      <button type="submit" className="button primary" disabled={request.busy}>Email me a sign-in link</button>
      <ErrorMessage>{request.error}</ErrorMessage>
    </form>
  );
}
