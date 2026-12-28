import { useApi } from '../api/ApiContext.ts';
import { formatDate } from '../dates.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import { useAction } from '../useAction.ts';
import { useLoaded } from '../useLoaded.ts';

const messages = {
  TooManyPasskeys: 'You can have up to 10 passkeys. Remove one first.',
  LastPasskey: 'An admin account must keep at least one passkey. Add another before you remove this one.',
};

export default function MyPasskeys({ onSignedOut }: { onSignedOut: () => void })
{
  const api = useApi();
  const passkeys = useLoaded(api.getPasskeys, onSignedOut);
  const change = useAction({ messages, onSignedOut });

  const changeAndReload = (action: () => Promise<void>) => change.run(async () =>
  {
    await action();
    passkeys.reload();
  });

  return (
    <section>
      <h2>Passkeys</h2>
      <p>A passkey signs you in with your fingerprint, face, screen lock or security key.</p>
      {passkeys.failed && <ErrorMessage>Your passkeys could not be loaded.</ErrorMessage>}
      {passkeys.data?.length === 0 && <p className="muted">You have no passkeys yet.</p>}
      <ul className="rows">
        {passkeys.data?.map((passkey) => (
          <li key={passkey.id}>
            <span>
              Added {formatDate(passkey.createdAt)}
              <span className="muted">{passkey.lastUsedAt === null ? ', not used yet' : `, last used ${formatDate(passkey.lastUsedAt)}`}</span>
            </span>
            <button
              type="button"
              className="button"
              aria-label={`Remove the passkey added ${formatDate(passkey.createdAt)}`}
              disabled={change.busy}
              onClick={() => changeAndReload(() => api.removePasskey(passkey.id))}>
              Remove
            </button>
          </li>
        ))}
      </ul>
      <button type="button" className="button" disabled={change.busy} onClick={() => changeAndReload(api.addPasskey)}>
        Add a passkey
      </button>
      <ErrorMessage>{change.error}</ErrorMessage>
    </section>
  );
}
