import { useState } from 'react';
import MyPasskeys from '../account/MyPasskeys.tsx';
import SignOutButton from '../account/SignOutButton.tsx';
import type { Session } from '../api/accounts.ts';
import Page from '../Page.tsx';
import ScreenHeading from '../result/ScreenHeading.tsx';
import AuditLog from './AuditLog.tsx';
import DeletionRequests from './DeletionRequests.tsx';
import User from './User.tsx';
import Users from './Users.tsx';

/** The navigation. A PRD that adds a console screen adds it here and below (PRD 0002 15.2). */
const screens = {
  users: 'Users',
  deletionRequests: 'Deletion requests',
  auditLog: 'Audit log',
  account: 'Your account',
};

type Screen =
  | { name: keyof typeof screens }
  | { name: 'user'; accountId: string };

type AdminConsoleProps = {
  session: Session;
  onSignedOut: () => void;
};

export default function AdminConsole({ session, onSignedOut }: AdminConsoleProps)
{
  const [screen, setScreen] = useState<Screen>({ name: 'users' });
  const openUser = (accountId: string) => setScreen({ name: 'user', accountId });

  const nav = (
    <nav aria-label="Admin console">
      {Object.entries(screens).map(([name, label]) => (
        <button
          key={name}
          type="button"
          className="nav-item"
          aria-current={screen.name === name ? 'page' : undefined}
          onClick={() => setScreen({ name: name as keyof typeof screens })}>
          {label}
        </button>
      ))}
      <SignOutButton onSignedOut={onSignedOut} />
    </nav>
  );

  return (
    <Page nav={nav} showDisclaimer={false}>
      {screen.name === 'users' && <Users session={session} onOpen={openUser} onSignedOut={onSignedOut} />}
      {screen.name === 'user' && (
        <User key={screen.accountId} accountId={screen.accountId} session={session} onSignedOut={onSignedOut} />
      )}
      {screen.name === 'deletionRequests' && <DeletionRequests onOpen={openUser} onSignedOut={onSignedOut} />}
      {screen.name === 'auditLog' && <AuditLog onOpen={openUser} onSignedOut={onSignedOut} />}
      {screen.name === 'account' && (
        <>
          <ScreenHeading>Your account</ScreenHeading>
          <p>{session.name}<br /><span className="muted">{session.email}</span></p>
          <MyPasskeys onSignedOut={onSignedOut} />
        </>
      )}
    </Page>
  );
}
