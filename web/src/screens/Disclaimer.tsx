import { useState } from 'react';
import { disclaimerText } from '../disclaimer.ts';

type DisclaimerProps = {
  onAcknowledge: () => Promise<void>;
  onBack: () => void;
};

export default function Disclaimer({ onAcknowledge, onBack }: DisclaimerProps)
{
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function acknowledge()
  {
    setBusy(true);
    setError(null);

    try
    {
      await onAcknowledge();
    }
    catch (failure)
    {
      setError(failure instanceof Error ? failure.message : String(failure));
      setBusy(false);
    }
  }

  return (
    <section>
      <h1>Before your first scenario</h1>
      <p>{disclaimerText}</p>
      <div className="actions">
        <button type="button" className="button primary" onClick={acknowledge} disabled={busy}>
          I understand
        </button>
        <button type="button" className="button" onClick={onBack} disabled={busy}>
          Back to the library
        </button>
      </div>
      {error && <p role="alert" className="error">{error}</p>}
    </section>
  );
}
