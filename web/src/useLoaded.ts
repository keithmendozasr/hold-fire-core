import { useCallback, useEffect, useState } from 'react';
import { ApiError } from './api/http.ts';

type Loaded<Data> = {
  data: Data | null;
  failed: boolean;
};

/** Loads data when the component appears and again on reload. `load` must stay the same between renders, or it loads forever. */
export function useLoaded<Data>(load: () => Promise<Data>, onSignedOut: () => void)
{
  const [loaded, setLoaded] = useState<Loaded<Data>>({ data: null, failed: false });
  const [version, setVersion] = useState(0);
  const reload = useCallback(() => setVersion((current) => current + 1), []);

  useEffect(() =>
  {
    let ignore = false;

    load()
      .then((data) =>
      {
        if (!ignore)
        {
          setLoaded({ data, failed: false });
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
          setLoaded((current) => ({ ...current, failed: true }));
        }
      });

    return () =>
    {
      ignore = true;
    };
  }, [load, onSignedOut, version]);

  return { ...loaded, reload };
}
