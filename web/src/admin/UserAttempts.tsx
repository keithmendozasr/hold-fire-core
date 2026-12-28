import { useCallback, useState } from 'react';
import type { AdminAttempt } from '../api/admin.ts';
import { useApi } from '../api/ApiContext.ts';
import { formatDateTime } from '../dates.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import { decisionLabels } from '../run/decisionLabels.ts';
import { noDecisionLabels } from '../run/noDecisionLabels.ts';
import { useLoaded } from '../useLoaded.ts';
import AttemptTextReader from './AttemptTextReader.tsx';
import Pager from './Pager.tsx';

function describe(attempt: AdminAttempt)
{
  switch (attempt.state)
  {
    case 'Submitted':
      return [
        attempt.decision === null ? null : decisionLabels[attempt.decision],
        attempt.score === null ? null : `${attempt.score} out of 5`,
        attempt.gradingStatus === 'NotGraded' ? 'not graded' : null,
        attempt.gradingStatus === 'Pending' ? 'being graded' : null,
      ].filter((part) => part !== null).join(', ');
    case 'NoDecisionSubmitted': return `No decision: ${attempt.noDecisionReason === null ? 'no reason' : noDecisionLabels[attempt.noDecisionReason]}`;
    case 'Abandoned': return 'Abandoned';
    default: return 'Running';
  }
}

type UserAttemptsProps = {
  accountId: string;
  canReadText: boolean;
  onSignedOut: () => void;
};

export default function UserAttempts({ accountId, canReadText, onSignedOut }: UserAttemptsProps)
{
  const api = useApi();
  const [number, setNumber] = useState(1);
  const load = useCallback(() => api.getAttempts(accountId, number), [api, accountId, number]);
  const attempts = useLoaded(load, onSignedOut);

  return (
    <section>
      <h2>Attempts</h2>
      {attempts.failed && <ErrorMessage>The attempts could not be loaded.</ErrorMessage>}
      {attempts.data?.total === 0 && <p className="muted">No attempts yet.</p>}
      <ul className="rows">
        {attempts.data?.items.map((attempt) => (
          <li key={attempt.id}>
            <span>
              {attempt.scenarioTitle}{attempt.kind === 'Replay' && ' (replay)'}
              <br />
              <span className="muted">{formatDateTime(attempt.startedAt)}: {describe(attempt)}</span>
            </span>
            {canReadText && (attempt.state === 'Submitted' || attempt.state === 'NoDecisionSubmitted') && (
              <AttemptTextReader attemptId={attempt.id} scenarioTitle={attempt.scenarioTitle} onSignedOut={onSignedOut} />
            )}
          </li>
        ))}
      </ul>
      {attempts.data && <Pager page={attempts.data} onChange={setNumber} />}
    </section>
  );
}
