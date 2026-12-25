import { useEffect, useState } from 'react';
import ScreenHeading from './ScreenHeading.tsx';

/** The server counts grading as interrupted from here on, and a scheduled job takes it over (PRD 0005 10.4). */
export const slowGradingMs = 90_000;

// A returning trainee's submit can be long past, and their result usually loads at once: do not call it slow before it had a chance.
const minSlowDelayMs = 2_000;

type GradingWaitProps = {
  since: number;
  onLeave?: () => void;
};

export default function GradingWait({ since, onLeave }: GradingWaitProps)
{
  const [slow, setSlow] = useState(false);

  useEffect(() =>
  {
    const timer = setTimeout(() => setSlow(true), Math.max(since + slowGradingMs - Date.now(), minSlowDelayMs));

    return () => clearTimeout(timer);
  }, [since]);

  return (
    <section>
      <ScreenHeading>Grading your answer</ScreenHeading>
      <p>This usually takes a few seconds. Grading carries on even if you leave this page.</p>
      <p role="status">
        {slow && 'This is taking longer than usual. You can wait here, or open Hold Fire again later in this browser to see your result.'}
      </p>
      {slow && onLeave && (
        <button type="button" className="button" onClick={onLeave}>Back to the library</button>
      )}
    </section>
  );
}
