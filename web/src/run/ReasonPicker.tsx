import { useId, useState, type SubmitEvent } from 'react';
import type { NoDecisionReason } from '../api/client.ts';
import { otherTextMaxLength, textLength } from './textRules.ts';

// Wording and codes from PRD 0004 4.2.
const reasons: [NoDecisionReason, string][] = [
  ['SceneReading', 'I couldn\'t tell what was happening in the scene.'],
  ['CueInterpretation', 'I saw what was happening but wasn\'t sure if it was a threat.'],
  ['Hesitation', 'I knew what to do but couldn\'t commit.'],
  ['FearOfError', 'I was afraid of making the wrong call.'],
  ['Pace', 'I ran out of time while still thinking it through.'],
  ['Distraction', 'I got distracted or missed the start.'],
  ['Other', 'Other'],
];

function otherTextProblem(otherText: string)
{
  const length = textLength(otherText);

  if (length === 0)
  {
    return 'Say why you didn\'t choose.';
  }

  return length > otherTextMaxLength ? `Keep it to ${otherTextMaxLength} characters or fewer.` : null;
}

type ReasonPickerProps = {
  onSubmit: (reason: NoDecisionReason, otherText: string | null) => Promise<void>;
};

export default function ReasonPicker({ onSubmit }: ReasonPickerProps)
{
  const [reason, setReason] = useState<NoDecisionReason | null>(null);
  const [otherText, setOtherText] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const otherTextId = useId();
  const problemId = useId();

  const problem = reason === 'Other' ? otherTextProblem(otherText) : null;

  async function submit(event: SubmitEvent<HTMLFormElement>)
  {
    event.preventDefault();

    if (reason === null)
    {
      return;
    }

    setBusy(true);
    setError(null);

    try
    {
      await onSubmit(reason, reason === 'Other' ? otherText : null);
    }
    catch (failure)
    {
      setError(failure instanceof Error ? failure.message : String(failure));
      setBusy(false);
    }
  }

  return (
    <form onSubmit={submit}>
      <h1>Time ran out</h1>
      <fieldset className="reasons">
        <legend>Why didn't you choose?</legend>
        {reasons.map(([code, label]) => (
          <label key={code} className="reason">
            <input
              type="radio"
              name="reason"
              value={code}
              checked={reason === code}
              onChange={() => setReason(code)} />
            {label}
          </label>
        ))}
      </fieldset>
      {reason === 'Other' && (
        <div className="field">
          <label htmlFor={otherTextId}>Tell us why</label>
          <textarea
            id={otherTextId}
            rows={3}
            value={otherText}
            onChange={(event) => setOtherText(event.target.value)}
            aria-invalid={problem !== null}
            aria-describedby={problemId} />
          <p id={problemId} className="field-message">
            {problem ?? `${textLength(otherText)} of ${otherTextMaxLength} characters`}
          </p>
        </div>
      )}
      <button type="submit" className="button primary" disabled={reason === null || problem !== null || busy}>
        Submit
      </button>
      {error && <p role="alert" className="error">{error}</p>}
    </form>
  );
}
