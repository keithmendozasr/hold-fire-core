import type { Session } from '../api/accounts.ts';
import { useApi } from '../api/ApiContext.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import ScreenHeading from '../result/ScreenHeading.tsx';
import { useAction } from '../useAction.ts';
import LinkRequest from './LinkRequest.tsx';

export default function SignIn({ onSignedIn }: { onSignedIn: (session: Session) => void })
{
  const api = useApi();
  const passkey = useAction();

  return (
    <section>
      <ScreenHeading>Sign in</ScreenHeading>
      <LinkRequest />
      <div className="alternative">
        <button
          type="button"
          className="button"
          disabled={passkey.busy}
          onClick={() => passkey.run(async () => onSignedIn(await api.signInWithPasskey()))}>
          Sign in with a passkey
        </button>
        <ErrorMessage>{passkey.error}</ErrorMessage>
      </div>
    </section>
  );
}
