import type { Session, SessionMode } from '../api/accounts.ts';
import { useApi } from '../api/ApiContext.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import ScreenHeading from '../result/ScreenHeading.tsx';
import { useAction } from '../useAction.ts';

type ChooseModeProps = {
  onChosen: (session: Session) => void;
  onSignedOut: () => void;
};

export default function ChooseMode({ onChosen, onSignedOut }: ChooseModeProps)
{
  const api = useApi();
  const choose = useAction({ onSignedOut });
  const chooseMode = (mode: SessionMode) => choose.run(async () => onChosen(await api.chooseMode(mode)));

  return (
    <section>
      <ScreenHeading>How do you want to continue?</ScreenHeading>
      <p>To switch later, sign out and sign in again.</p>
      <div className="actions">
        <button type="button" className="button primary" disabled={choose.busy} onClick={() => chooseMode('Admin')}>
          As an admin
        </button>
        <button type="button" className="button" disabled={choose.busy} onClick={() => chooseMode('Trainee')}>
          As a trainee
        </button>
      </div>
      <ErrorMessage>{choose.error}</ErrorMessage>
    </section>
  );
}
