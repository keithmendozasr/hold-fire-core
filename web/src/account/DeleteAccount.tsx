import { useState } from 'react';
import type { DeletionRequest } from '../api/accounts.ts';
import { useApi } from '../api/ApiContext.ts';
import { formatDate } from '../dates.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import { useAction } from '../useAction.ts';
import { useLoaded } from '../useLoaded.ts';

export default function DeleteAccount({ onSignedOut }: { onSignedOut: () => void })
{
  const api = useApi();
  const request = useLoaded(api.getDeletionRequest, onSignedOut);
  const change = useAction({ onSignedOut });
  const [confirming, setConfirming] = useState(false);

  const changeAndReload = (action: () => Promise<DeletionRequest>) => change.run(async () =>
  {
    await action();
    setConfirming(false);
    request.reload();
  });

  return (
    <section>
      <h2>Delete your account</h2>
      {request.failed && <ErrorMessage>This could not be loaded.</ErrorMessage>}
      {request.data !== null && request.data.requestedAt !== null && (
        <>
          <p role="status">
            We received your request on {formatDate(request.data.requestedAt)}. An admin will carry it out within 10 business days, and we will email you when it is done. Until then your account works as before.
          </p>
          <button type="button" className="button" disabled={change.busy} onClick={() => changeAndReload(api.withdrawDeletion)}>
            Keep my account
          </button>
        </>
      )}
      {request.data?.requestedAt === null && (
        <>
          <p>This removes your account, everything you wrote, and your results and feedback. Figures that do not identify you stay in our reports. It cannot be undone once an admin has carried it out.</p>
          {!confirming && (
            <button type="button" className="button" onClick={() => setConfirming(true)}>Ask for deletion</button>
          )}
          {confirming && (
            <div role="group" aria-label="Confirm deletion">
              <p><strong>Ask us to delete your account?</strong></p>
              <div className="actions">
                <button type="button" className="button" disabled={change.busy} onClick={() => changeAndReload(api.requestDeletion)}>
                  Yes, delete my account
                </button>
                <button type="button" className="button" disabled={change.busy} onClick={() => setConfirming(false)}>
                  Cancel
                </button>
              </div>
            </div>
          )}
        </>
      )}
      <ErrorMessage>{change.error}</ErrorMessage>
    </section>
  );
}
