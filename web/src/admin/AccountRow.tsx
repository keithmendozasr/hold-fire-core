import type { AdminAccount } from '../api/admin.ts';
import { formatDate } from '../dates.ts';
import { roleLabels, statusLabel } from './labels.ts';

type AccountRowProps = {
  account: AdminAccount;
  onOpen: (id: string) => void;
};

export default function AccountRow({ account, onOpen }: AccountRowProps)
{
  const label = account.name ?? account.email ?? account.id;

  return (
    <li>
      <span>
        <button type="button" className="text-button" onClick={() => onOpen(account.id)}>{label}</button>
        <br />
        <span className="muted">
          {account.name !== null && <>{account.email}<br /></>}
          {roleLabels[account.role]}, {account.attemptCount} {account.attemptCount === 1 ? 'attempt' : 'attempts'}
          {account.deletionRequestedAt !== null && `, asked for deletion on ${formatDate(account.deletionRequestedAt)}`}
        </span>
      </span>
      <span className="done">{statusLabel(account)}</span>
    </li>
  );
}
