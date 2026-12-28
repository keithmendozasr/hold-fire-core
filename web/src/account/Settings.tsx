import type { Session } from '../api/accounts.ts';
import ScreenHeading from '../result/ScreenHeading.tsx';
import DeleteAccount from './DeleteAccount.tsx';
import MyPasskeys from './MyPasskeys.tsx';

type SettingsProps = {
  session: Session;
  onSignedOut: () => void;
};

/** An admin who signed in to train has only a trainee's access, so their account is out of reach here (ADR 0005). */
export default function Settings({ session, onSignedOut }: SettingsProps)
{
  return (
    <>
      <section>
        <ScreenHeading>Account settings</ScreenHeading>
        <p>{session.name}<br /><span className="muted">{session.email}</span></p>
        {session.role !== 'Trainee' && <p>To manage your passkeys, sign out and sign in again as an admin.</p>}
      </section>
      {session.role === 'Trainee' && (
        <>
          <MyPasskeys onSignedOut={onSignedOut} />
          <DeleteAccount onSignedOut={onSignedOut} />
        </>
      )}
    </>
  );
}
