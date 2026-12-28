import { useId, useState, type SubmitEvent } from 'react';
import type { AttemptText } from '../api/admin.ts';
import { useApi } from '../api/ApiContext.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import { useAction } from '../useAction.ts';

const reasonMaxLength = 500;

const messages = {
  ReasonMissing: 'Give a reason first.',
  ReasonTooLong: 'The reason is too long.',
  ReasonNamesTrainee: 'Leave the trainee\'s name and email address out of the reason.',
};

type AttemptTextReaderProps = {
  attemptId: string;
  scenarioTitle: string;
  onSignedOut: () => void;
};

/** Asks for a reason each time, since each read is recorded with one (PRD 0002 17.4). */
export default function AttemptTextReader({ attemptId, scenarioTitle, onSignedOut }: AttemptTextReaderProps)
{
  const api = useApi();
  const read = useAction({ messages, onSignedOut });
  const reasonId = useId();
  const [asking, setAsking] = useState(false);
  const [reason, setReason] = useState('');
  const [text, setText] = useState<AttemptText | null>(null);

  function close()
  {
    setAsking(false);
    setReason('');
    setText(null);
  }

  function submit(event: SubmitEvent)
  {
    event.preventDefault();
    read.run(async () => setText(await api.readAttemptText(attemptId, reason)));
  }

  if (!asking)
  {
    return (
      <button
        type="button"
        className="button"
        aria-label={`Read the answer to ${scenarioTitle}`}
        onClick={() => setAsking(true)}>
        Read the answer
      </button>
    );
  }

  if (text !== null)
  {
    return (
      <div className="attempt-text" role="region" aria-label={`Answer to ${scenarioTitle}`}>
        <Passage heading="Reasoning" lines={[text.reasoning]} />
        <Passage heading="Other reason" lines={[text.noDecisionOtherText]} />
        <Passage heading="Feedback" lines={[text.feedback]} />
        <Passage heading="Questions" lines={text.questions} />
        <Passage heading="Points covered" lines={text.pointsCovered} />
        <Passage heading="Points missed" lines={text.pointsMissed} />
        <button type="button" className="button" onClick={close}>Hide</button>
      </div>
    );
  }

  return (
    <form className="attempt-text" onSubmit={submit}>
      <div className="field">
        <label htmlFor={reasonId}>Why do you need to read this?</label>
        <textarea
          id={reasonId}
          rows={2}
          required
          maxLength={reasonMaxLength}
          value={reason}
          onChange={(event) => setReason(event.target.value)} />
        <p className="field-message">Your reason goes in the audit log for good. Leave out names, email addresses and quotes.</p>
      </div>
      <div className="actions">
        <button type="submit" className="button" disabled={read.busy}>Read</button>
        <button type="button" className="button" disabled={read.busy} onClick={close}>Cancel</button>
      </div>
      <ErrorMessage>{read.error}</ErrorMessage>
    </form>
  );
}

function Passage({ heading, lines }: { heading: string; lines: (string | null)[] })
{
  const given = lines.filter((line) => line !== null);

  return given.length === 0 ? null : (
    <>
      <h3>{heading}</h3>
      {given.map((line, index) => <p key={index} className="feedback">{line}</p>)}
    </>
  );
}
