import { useApi } from '../api/ApiContext.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import { useAction } from '../useAction.ts';

/** Says so when signing out fails, since the user may walk away from a shared computer. */
export default function SignOutButton({ onSignedOut }: { onSignedOut: () => void })
{
  const api = useApi();
  const signOut = useAction({ onSignedOut });

  return (
    <>
      <button
        type="button"
        className="nav-item"
        disabled={signOut.busy}
        onClick={() => signOut.run(async () =>
        {
          await api.signOut();
          onSignedOut();
        })}>
        Sign out
      </button>
      <ErrorMessage>{signOut.error === null ? null : 'You are still signed in. Try again.'}</ErrorMessage>
    </>
  );
}
