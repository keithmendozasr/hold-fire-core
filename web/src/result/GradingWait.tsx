import { useEffect, useState } from 'react';
import ScreenHeading from './ScreenHeading.tsx';

/** The server counts grading as interrupted from here on, and a scheduled job takes it over (PRD 0005 10.4). */
export const slowGradingMs = 90_000;

// A returning trainee's submit can be long past, and their result usually loads at once: do not call it slow before it had a chance.
const minSlowDelayMs = 2_000;

type GradingWaitProps = {
  since: number;
  notFoundYet?: boolean;
  onLeave?: () => void;
};

export default function GradingWait({ since, notFoundYet = false, onLeave }: GradingWaitProps)
{
  const [slow, setSlow] = useState(false);

  useEffect(() =>
  {
    const timer = setTimeout(() => setSlow(true), Math.max(since + slowGradingMs - Date.now(), minSlowDelayMs));

    return () => clearTimeout(timer);
  }, [since]);

  return (
    <section>
      <ScreenHeading>Preparing your result</ScreenHeading>
      {!notFoundYet && <p>This usually takes a few seconds. It carries on even if you leave this page.</p>}
      <p role="status">
        {notFoundYet && 'We have not received your answer yet. It may still be on its way. If you leave now, you may not be able to start this scenario again for a few minutes.'}
        {slow && !notFoundYet && 'This is taking longer than usual. You can wait here, or open Hold Fire again later in this browser to see your result.'}
      </p>
      {(slow || notFoundYet) && onLeave && (
        <button type="button" className="button" onClick={onLeave}>Back to the library</button>
      )}
    </section>
  );
}
