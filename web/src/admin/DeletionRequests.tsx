import { useCallback, useState } from 'react';
import { useApi } from '../api/ApiContext.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import ScreenHeading from '../result/ScreenHeading.tsx';
import { useLoaded } from '../useLoaded.ts';
import AccountRow from './AccountRow.tsx';
import Pager from './Pager.tsx';

type DeletionRequestsProps = {
  onOpen: (accountId: string) => void;
  onSignedOut: () => void;
};

export default function DeletionRequests({ onOpen, onSignedOut }: DeletionRequestsProps)
{
  const api = useApi();
  const [number, setNumber] = useState(1);
  const load = useCallback(() => api.getDeletionRequests(number), [api, number]);
  const requests = useLoaded(load, onSignedOut);

  return (
    <section>
      <ScreenHeading>Deletion requests</ScreenHeading>
      <p>Carry out each one within 10 business days of the request. Open the account to do it.</p>
      {requests.failed && <ErrorMessage>The requests could not be loaded.</ErrorMessage>}
      {requests.data?.total === 0 && <p className="muted">Nobody is waiting.</p>}
      <ul className="rows">
        {requests.data?.items.map((account) => <AccountRow key={account.id} account={account} onOpen={onOpen} />)}
      </ul>
      {requests.data && <Pager page={requests.data} onChange={setNumber} />}
    </section>
  );
}
