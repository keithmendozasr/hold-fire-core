import { useCallback, useState } from 'react';
import type { AuditEntry } from '../api/admin.ts';
import { useApi } from '../api/ApiContext.ts';
import { formatDateTime } from '../dates.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import ScreenHeading from '../result/ScreenHeading.tsx';
import { useLoaded } from '../useLoaded.ts';
import { roleLabels } from './labels.ts';
import Pager from './Pager.tsx';

const actionLabels: Partial<Record<string, string>> = {
  AccountCreated: 'Created the account',
  InvitationSent: 'Sent the invitation again',
  PasskeySetupLinkIssued: 'Issued a passkey setup link',
  PasskeyAdded: 'Added a passkey',
  PasskeyRemoved: 'Removed a passkey',
  AccountDisabled: 'Disabled the account',
  AccountEnabled: 'Enabled the account',
  RoleChanged: 'Changed the role',
  ReasoningPermissionGranted: 'Granted the reasoning permission',
  ReasoningPermissionRemoved: 'Removed the reasoning permission',
  AccountDeleted: 'Deleted the account',
  ReasoningRead: 'Read a trainee\'s text',
};

function actorOf(entry: AuditEntry)
{
  if (entry.actorAccountId === null)
  {
    return 'Operator, in the database';
  }

  return entry.actorEmail ?? `Deleted account ${entry.actorAccountId}`;
}

type AuditLogProps = {
  onOpen: (accountId: string) => void;
  onSignedOut: () => void;
};

export default function AuditLog({ onOpen, onSignedOut }: AuditLogProps)
{
  const api = useApi();
  const [number, setNumber] = useState(1);
  const load = useCallback(() => api.getAuditLog(number), [api, number]);
  const log = useLoaded(load, onSignedOut);

  return (
    <section>
      <ScreenHeading>Audit log</ScreenHeading>
      {log.failed && <ErrorMessage>The log could not be loaded.</ErrorMessage>}
      {log.data?.total === 0 && <p className="muted">Nothing is recorded yet.</p>}
      <ul className="rows">
        {log.data?.items.map((entry) => (
          <li key={entry.id}>
            <span>
              {actionLabels[entry.action] ?? entry.action}{entry.role !== null && `: ${roleLabels[entry.role]}`}
              <br />
              <span className="muted">
                {formatDateTime(entry.at)}, {actorOf(entry)}
                {entry.reason !== null && <><br />Reason: {entry.reason}</>}
                <br />
                {entry.targetKind === 'Account'
                  ? <button type="button" className="text-button id" onClick={() => onOpen(entry.targetId)}>{entry.targetId}</button>
                  : <span className="id">Attempt {entry.targetId}</span>}
              </span>
            </span>
          </li>
        ))}
      </ul>
      {log.data && <Pager page={log.data} onChange={setNumber} />}
    </section>
  );
}
