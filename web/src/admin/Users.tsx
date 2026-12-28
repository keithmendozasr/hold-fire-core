import { useCallback, useState, type SubmitEvent } from 'react';
import type { Session } from '../api/accounts.ts';
import { useApi } from '../api/ApiContext.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import ScreenHeading from '../result/ScreenHeading.tsx';
import { useLoaded } from '../useLoaded.ts';
import AccountRow from './AccountRow.tsx';
import NewAccount from './NewAccount.tsx';
import Pager from './Pager.tsx';

type UsersProps = {
  session: Session;
  onOpen: (accountId: string) => void;
  onSignedOut: () => void;
};

export default function Users({ session, onOpen, onSignedOut }: UsersProps)
{
  const api = useApi();
  const [typed, setTyped] = useState('');
  const [query, setQuery] = useState({ search: '', page: 1 });
  const load = useCallback(() => api.getAccounts(query.search, query.page), [api, query]);
  const accounts = useLoaded(load, onSignedOut);

  function search(event: SubmitEvent)
  {
    event.preventDefault();
    setQuery({ search: typed, page: 1 });
  }

  return (
    <>
      <section>
        <ScreenHeading>Users</ScreenHeading>
        <form role="search" className="search" onSubmit={search}>
          <div className="field">
            <label htmlFor="search">Name or email address</label>
            <input id="search" type="search" value={typed} onChange={(event) => setTyped(event.target.value)} />
          </div>
          <button type="submit" className="button">Search</button>
        </form>
        {accounts.failed && <ErrorMessage>The users could not be loaded.</ErrorMessage>}
        {accounts.data?.total === 0 && <p className="muted">No user matches.</p>}
        <ul className="rows">
          {accounts.data?.items.map((account) => <AccountRow key={account.id} account={account} onOpen={onOpen} />)}
        </ul>
        {accounts.data && <Pager page={accounts.data} onChange={(page) => setQuery({ ...query, page })} />}
      </section>
      <NewAccount canCreateAdmins={session.role === 'SuperAdmin'} onCreated={accounts.reload} onSignedOut={onSignedOut} />
    </>
  );
}
