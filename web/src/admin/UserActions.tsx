import { useState } from 'react';
import type { AccountRole, Session } from '../api/accounts.ts';
import { accountRefusals, type AccountChange, type AdminAccount } from '../api/admin.ts';
import { useApi } from '../api/ApiContext.ts';
import ConfirmButton from '../ConfirmButton.tsx';
import ErrorMessage from '../ErrorMessage.tsx';
import { useAction } from '../useAction.ts';
import { roleLabels } from './labels.ts';

const adminDomain = '@holdfire.app';

const roleEffects: Record<AccountRole, string> = {
  Trainee: 'They lose admin access and are signed out.',
  Admin: 'They are signed out. A trainee who becomes an admin also gets a link to set up a new passkey.',
  SuperAdmin: 'They can then manage admins and read every answer. They are signed out.',
};

type UserActionsProps = {
  account: AdminAccount;
  session: Session;
  onChanged: () => void;
  onDeleted: (outcome: string) => void;
  onSignedOut: () => void;
};

/** Offers what the API would allow. The API checks again, so this is a convenience and not the control (PRD 0002 15.1). */
export default function UserActions({ account, session, onChanged, onDeleted, onSignedOut }: UserActionsProps)
{
  const api = useApi();
  const change = useAction({ messages: accountRefusals, onSignedOut });
  const [outcome, setOutcome] = useState<string | null>(null);

  const isSuperAdmin = session.role === 'SuperAdmin';
  const isAdminAccount = account.role !== 'Trainee';
  const isActive = account.status === 'Active';
  const possibleRoles = (Object.keys(roleLabels) as AccountRole[])
    .filter((role) => role !== account.role && (role === 'Trainee' || account.email?.endsWith(adminDomain)));

  const apply = (done: string, action: () => Promise<AccountChange>) => change.run(async () =>
  {
    setOutcome(null);

    const { emailSent } = await action();

    setOutcome(emailSent === false ? `${done} The email could not be sent, so send it again.` : done);
    onChanged();
  });

  const remove = () => change.run(async () =>
  {
    const { emailSent } = await api.deleteAccount(account.id);

    onDeleted(emailSent
      ? 'The account is gone, and we told the user by email.'
      : 'The account is gone, but the email to the user could not be sent.');
  });

  if (account.id === session.accountId)
  {
    return <section><h2>Manage</h2><p>This is your own account. Another super-admin has to change it.</p></section>;
  }

  if (isAdminAccount && !isSuperAdmin)
  {
    return <section><h2>Manage</h2><p>Only a super-admin can change an admin account.</p></section>;
  }

  return (
    <section>
      <h2>Manage</h2>
      <div className="actions">
        {isActive && !account.isSetUp && (
          <button
            type="button"
            className="button"
            disabled={change.busy}
            onClick={() => apply('We sent a new invitation.', () => api.resendInvitation(account.id))}>
            Send the invitation again
          </button>
        )}
        {isActive && account.isSetUp && isAdminAccount && (
          <ConfirmButton
            label="Send a passkey setup link"
            question="This removes all their passkeys and signs them out. Send the link?"
            confirmLabel="Yes, send the link"
            busy={change.busy}
            onConfirm={() => apply('We sent a passkey setup link.', () => api.sendPasskeySetupLink(account.id))} />
        )}
        {account.role === 'Admin' && (
          <button
            type="button"
            className="button"
            disabled={change.busy}
            onClick={() => apply(
              account.canReadReasoning ? 'They can no longer read answers.' : 'They can now read answers.',
              () => api.setReasoningPermission(account.id, !account.canReadReasoning))}>
            {account.canReadReasoning ? 'Stop them reading answers' : 'Let them read answers'}
          </button>
        )}
        {isSuperAdmin && possibleRoles.map((role) => (
          <ConfirmButton
            key={role}
            label={`Make ${roleLabels[role].toLowerCase()}`}
            question={`Change the role to ${roleLabels[role].toLowerCase()}? ${roleEffects[role]}`}
            confirmLabel="Yes, change the role"
            busy={change.busy}
            onConfirm={() => apply('The role was changed.', () => api.changeRole(account.id, role))} />
        ))}
        {isActive
          ? (
            <ConfirmButton
              label="Disable"
              question="They are signed out at once and cannot sign in until you enable the account. Disable it?"
              confirmLabel="Yes, disable it"
              busy={change.busy}
              onConfirm={() => apply('The account is disabled.', () => api.disableAccount(account.id))} />
          )
          : (
            <button
              type="button"
              className="button"
              disabled={change.busy}
              onClick={() => apply('The account is enabled.', () => api.enableAccount(account.id))}>
              Enable
            </button>
          )}
        {(isAdminAccount || account.deletionRequestedAt !== null) && (
          <ConfirmButton
            label="Delete the account"
            question="This removes the account, its answers and its results for good. Delete it?"
            confirmLabel="Yes, delete it"
            busy={change.busy}
            onConfirm={remove} />
        )}
      </div>
      <ErrorMessage>{change.error}</ErrorMessage>
      {outcome !== null && <p role="status">{outcome}</p>}
    </section>
  );
}
