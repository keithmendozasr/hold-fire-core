import { useId, useState, type SubmitEvent } from 'react';
import type { Decision } from '../api/client.ts';
import { reasoningMaxLength, reasoningMinLength, textLength } from './textRules.ts';

const decisionLabels: Record<Decision, string> = { Shoot: 'Shoot', NoShoot: 'No Shoot' };

const formatCount = (count: number) => count.toLocaleString('en-US');

function lengthMessage(length: number)
{
  if (length < reasoningMinLength)
  {
    return { problem: true, text: `Write at least ${reasoningMinLength} characters. ${formatCount(length)} so far.` };
  }

  if (length > reasoningMaxLength)
  {
    return { problem: true, text: `Keep it to ${formatCount(reasoningMaxLength)} characters or fewer. ${formatCount(length)} now.` };
  }

  return { problem: false, text: `${formatCount(length)} of ${formatCount(reasoningMaxLength)} characters` };
}

type ReasoningProps = {
  decision: Decision;
  onSubmit: (reasoning: string) => Promise<void>;
};

export default function Reasoning({ decision, onSubmit }: ReasoningProps)
{
  const [reasoning, setReasoning] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const fieldId = useId();
  const messageId = useId();

  const message = lengthMessage(textLength(reasoning));

  async function submit(event: SubmitEvent<HTMLFormElement>)
  {
    event.preventDefault();
    setBusy(true);
    setError(null);

    try
    {
      await onSubmit(reasoning);
    }
    catch (failure)
    {
      setError(failure instanceof Error ? failure.message : String(failure));
      setBusy(false);
    }
  }

  return (
    <form onSubmit={submit}>
      <h1>Your reasoning</h1>
      <p>You chose <strong>{decisionLabels[decision]}</strong>.</p>
      <div className="field">
        <label htmlFor={fieldId}>What did you see, and why did you make that call?</label>
        <textarea
          id={fieldId}
          rows={8}
          value={reasoning}
          onChange={(event) => setReasoning(event.target.value)}
          aria-invalid={message.problem && reasoning !== ''}
          aria-describedby={messageId} />
        <p id={messageId} className="field-message">{message.text}</p>
      </div>
      <button type="submit" className="button primary" disabled={message.problem || busy}>
        Submit
      </button>
      {error && <p role="alert" className="error">{error}</p>}
    </form>
  );
}
