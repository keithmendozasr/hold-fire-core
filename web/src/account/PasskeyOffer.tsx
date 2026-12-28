import { useApi } from '../api/ApiContext.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import ScreenHeading from '../result/ScreenHeading.tsx';
import { useAction } from '../useAction.ts';

type PasskeyOfferProps = {
  onDone: () => void;
  onSignedOut: () => void;
};

/** Shown once, after a trainee's invitation. They can skip it, since an emailed link always works for them. */
export default function PasskeyOffer({ onDone, onSignedOut }: PasskeyOfferProps)
{
  const api = useApi();
  const add = useAction({ onSignedOut });

  return (
    <section>
      <ScreenHeading>Sign in faster next time?</ScreenHeading>
      <p>With a passkey you sign in with your fingerprint, face or screen lock instead of an emailed link. You can add one later in your settings.</p>
      <div className="actions">
        <button
          type="button"
          className="button primary"
          disabled={add.busy}
          onClick={() => add.run(async () =>
          {
            await api.addPasskey();
            onDone();
          })}>
          Add a passkey
        </button>
        <button type="button" className="button" disabled={add.busy} onClick={onDone}>Not now</button>
      </div>
      <ErrorMessage>{add.error}</ErrorMessage>
    </section>
  );
}
