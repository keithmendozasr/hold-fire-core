import { useState } from 'react';

type ConfirmButtonProps = {
  label: string;
  question: string;
  confirmLabel: string;
  busy: boolean;
  onConfirm: () => Promise<void>;
};

/** A button that asks before it acts, for what cannot be undone or ends someone's session. */
export default function ConfirmButton({ label, question, confirmLabel, busy, onConfirm }: ConfirmButtonProps)
{
  const [asking, setAsking] = useState(false);

  if (!asking)
  {
    return <button type="button" className="button" disabled={busy} onClick={() => setAsking(true)}>{label}</button>;
  }

  return (
    <div role="group" aria-label={label} className="confirm">
      <p><strong>{question}</strong></p>
      <div className="actions">
        <button
          type="button"
          className="button"
          disabled={busy}
          onClick={async () =>
          {
            await onConfirm();
            setAsking(false);
          }}>
          {confirmLabel}
        </button>
        <button type="button" className="button" disabled={busy} onClick={() => setAsking(false)}>Cancel</button>
      </div>
    </div>
  );
}
