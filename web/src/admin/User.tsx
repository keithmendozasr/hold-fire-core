import { useCallback, useState } from 'react';
import type { Session } from '../api/accounts.ts';
import type { AdminAccount } from '../api/admin.ts';
import { useApi } from '../api/ApiContext.ts';
import { ApiError } from '../api/http.ts';
import { formatDate } from '../dates.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import ScreenHeading from '../result/ScreenHeading.tsx';
import { useLoaded } from '../useLoaded.ts';
import { roleLabels, statusLabel } from './labels.ts';
import UserActions from './UserActions.tsx';
import UserAttempts from './UserAttempts.tsx';

type UserProps = {
  accountId: string;
  session: Session;
  onSignedOut: () => void;
};

export default function User({ accountId, session, onSignedOut }: UserProps)
{
  const api = useApi();
  const [deletedOutcome, setDeletedOutcome] = useState<string | null>(null);

  const load = useCallback(async (): Promise<AdminAccount | 'missing'> =>
  {
    try
    {
      return await api.getAccount(accountId);
    }
    catch (failure)
    {
      if (failure instanceof ApiError && failure.status === 404)
      {
        return 'missing';
      }

      throw failure;
    }
  }, [api, accountId]);

  const { data: account, failed, reload } = useLoaded(load, onSignedOut);

  if (deletedOutcome !== null)
  {
    return (
      <section>
        <ScreenHeading>Account deleted</ScreenHeading>
        <p role="status">{deletedOutcome}</p>
      </section>
    );
  }

  if (account === null)
  {
    return failed
      ? <ErrorMessage>The account could not be loaded.</ErrorMessage>
      : <p className="muted">Loading the account…</p>;
  }

  if (account === 'missing')
  {
    return (
      <section>
        <ScreenHeading>No such account</ScreenHeading>
        <p>It may have been deleted. Account ID: <span className="id">{accountId}</span></p>
      </section>
    );
  }

  return (
    <>
      <section>
        <ScreenHeading>{account.name ?? account.email ?? 'User'}</ScreenHeading>
        <dl className="facts">
          <dt>Email address</dt>
          <dd>{account.email ?? 'None'}</dd>
          <dt>Role</dt>
          <dd>{roleLabels[account.role]}</dd>
          <dt>Status</dt>
          <dd>{statusLabel(account)}</dd>
          <dt>Created</dt>
          <dd>{formatDate(account.createdAt)}</dd>
          <dt>Attempts</dt>
          <dd>{account.attemptCount}</dd>
          {account.role !== 'Trainee' && (
            <>
              <dt>Can read trainees' answers</dt>
              <dd>{account.canReadReasoning ? 'Yes' : 'No'}</dd>
            </>
          )}
          {account.deletionRequestedAt !== null && (
            <>
              <dt>Asked for deletion</dt>
              <dd>{formatDate(account.deletionRequestedAt)}</dd>
            </>
          )}
          <dt>Account ID</dt>
          <dd className="id">{account.id}</dd>
        </dl>
      </section>
      <UserActions
        account={account}
        session={session}
        onChanged={reload}
        onDeleted={setDeletedOutcome}
        onSignedOut={onSignedOut} />
      <UserAttempts accountId={account.id} canReadText={session.canReadReasoning} onSignedOut={onSignedOut} />
    </>
  );
}
