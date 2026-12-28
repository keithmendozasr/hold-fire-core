import { useEffect, useState } from 'react';
import type { TraineeLibrary } from '../api/client.ts';
import { ApiError } from '../api/http.ts';
import { useApi } from '../api/ApiContext.ts';

const releaseDateFormat = new Intl.DateTimeFormat('en-US', { dateStyle: 'medium', timeZone: 'UTC' });

const formatReleaseDate = (isoDate: string) => releaseDateFormat.format(new Date(`${isoDate}T00:00:00Z`));

const startRefusals: Partial<Record<string, string>> = {
  AttemptAlreadyRunning: 'An attempt at this scenario is already running, maybe in another tab. Finish it there, or try again in 5 minutes.',
  CurrentCycleNotDone: 'Replays open once this cycle\'s scenario is done.',
};

type LibraryProps = {
  onSignedOut: () => void;
  onStart: (schedulingId: string) => Promise<void>;
};

export default function Library({ onSignedOut, onStart }: LibraryProps)
{
  const api = useApi();
  const [library, setLibrary] = useState<TraineeLibrary | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [startError, setStartError] = useState<string | null>(null);
  const [starting, setStarting] = useState(false);

  async function start(schedulingId: string)
  {
    setStarting(true);
    setStartError(null);

    try
    {
      await onStart(schedulingId);
    }
    catch (failure)
    {
      const refusal = failure instanceof ApiError && failure.code !== null ? startRefusals[failure.code] : undefined;

      setStartError(refusal ?? 'The scenario could not be started. Try again.');
      setStarting(false);
    }
  }

  useEffect(() =>
  {
    let ignore = false;

    api.getLibrary()
      .then((loaded) =>
      {
        if (!ignore)
        {
          setLibrary(loaded);
        }
      })
      .catch((failure) =>
      {
        if (ignore)
        {
          return;
        }

        if (failure instanceof ApiError && failure.status === 401)
        {
          onSignedOut();
        }
        else
        {
          setError('The library could not be loaded. Try again.');
        }
      });

    return () =>
    {
      ignore = true;
    };
  }, [api, onSignedOut]);

  if (error)
  {
    return <p role="alert" className="error">{error}</p>;
  }

  if (!library)
  {
    return <p className="muted">Loading the library…</p>;
  }

  const current = library.currentCycle;
  const currentScenario = library.scenarios.find((scenario) => scenario.scenarioId === current?.scenarioId);

  return (
    <>
      <section className="current">
        <h1>Library</h1>
        {!current && <p className="muted">No scenario has been released yet.</p>}
        {current && !current.done && (
          <>
            <p>This cycle's scenario: <strong>{currentScenario?.title}</strong></p>
            <button type="button" className="button primary" onClick={() => start(current.schedulingId)} disabled={starting}>
              Take the next scenario
            </button>
          </>
        )}
        {current?.done && (
          <p className="muted">You've done this cycle's scenario. Replay any released scenario below.</p>
        )}
        {startError && <p role="alert" className="error">{startError}</p>}
      </section>

      <section>
        <h2>Scenarios</h2>
        <ul className="scenarios">
          {library.scenarios.map((scenario) => (
            <li key={scenario.scenarioId}>
              <span className="title">{scenario.title}</span>
              <ul className="schedulings">
                {scenario.schedulings.map((scheduling) => (
                  <li key={scheduling.schedulingId}>
                    <span className="muted">Released {formatReleaseDate(scheduling.releaseDate)}</span>
                    {scheduling.done && <span className="done">Done</span>}
                    {library.replaysOpen && scheduling.canStart && (
                      <button type="button" className="button" onClick={() => start(scheduling.schedulingId)} disabled={starting}>
                        Replay
                      </button>
                    )}
                  </li>
                ))}
              </ul>
            </li>
          ))}
        </ul>
      </section>
    </>
  );
}
