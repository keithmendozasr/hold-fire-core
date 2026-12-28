import { useState, type SubmitEvent } from 'react';
import type { AccountRole } from '../api/accounts.ts';
import { accountRefusals } from '../api/admin.ts';
import { useApi } from '../api/ApiContext.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import { useAction } from '../useAction.ts';
import { roleLabels } from './labels.ts';

type NewAccountProps = {
  /** Only a super-admin can create an admin (PRD 0002 15.4). */
  canCreateAdmins: boolean;

  onCreated: () => void;
  onSignedOut: () => void;
};

export default function NewAccount({ canCreateAdmins, onCreated, onSignedOut }: NewAccountProps)
{
  const api = useApi();
  const create = useAction({ messages: accountRefusals, onSignedOut });
  const [email, setEmail] = useState('');
  const [role, setRole] = useState<AccountRole>('Trainee');
  const [outcome, setOutcome] = useState<string | null>(null);

  function submit(event: SubmitEvent)
  {
    event.preventDefault();
    setOutcome(null);
    create.run(async () =>
    {
      const { account, emailSent } = await api.createAccount(email, role);

      setOutcome(emailSent
        ? `We sent an invitation to ${account.email}.`
        : `The account for ${account.email} was created, but its invitation could not be sent. Open the account to send it again.`);
      setEmail('');
      onCreated();
    });
  }

  return (
    <section>
      <h2>Invite a user</h2>
      <form onSubmit={submit}>
        <div className="field">
          <label htmlFor="new-email">Email address</label>
          <input
            id="new-email"
            type="email"
            autoComplete="off"
            required
            value={email}
            onChange={(event) => setEmail(event.target.value)} />
        </div>
        {canCreateAdmins && (
          <div className="field">
            <label htmlFor="new-role">Role</label>
            <select id="new-role" value={role} onChange={(event) => setRole(event.target.value as AccountRole)}>
              {Object.entries(roleLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </select>
          </div>
        )}
        <button type="submit" className="button primary" disabled={create.busy}>Send the invitation</button>
        <ErrorMessage>{create.error}</ErrorMessage>
        {outcome !== null && <p role="status">{outcome}</p>}
      </form>
    </section>
  );
}
