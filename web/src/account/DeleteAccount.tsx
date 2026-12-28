import type { DeletionRequest } from '../api/accounts.ts';
import { useApi } from '../api/ApiContext.ts';
import ConfirmButton from '../ConfirmButton.tsx';
import { formatDate } from '../dates.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import { useAction } from '../useAction.ts';
import { useLoaded } from '../useLoaded.ts';

export default function DeleteAccount({ onSignedOut }: { onSignedOut: () => void })
{
  const api = useApi();
  const request = useLoaded(api.getDeletionRequest, onSignedOut);
  const change = useAction({ onSignedOut });

  const changeAndReload = (action: () => Promise<DeletionRequest>) => change.run(async () =>
  {
    await action();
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
          <ConfirmButton
            label="Ask for deletion"
            question="Ask us to delete your account?"
            confirmLabel="Yes, delete my account"
            busy={change.busy}
            onConfirm={() => changeAndReload(api.requestDeletion)} />
        </>
      )}
      <ErrorMessage>{change.error}</ErrorMessage>
    </section>
  );
}
