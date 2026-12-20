import { useEffect } from 'react';
import { useApi } from '../api/ApiContext.ts';

/**
 * Hiding the page counts as leaving, not only closing it (PRD 0004 6.1). If the report is lost, the server's
 * 5-minute inactivity rule ends the attempt instead.
 */
export function useLeaveReporting(attemptId: string, active: boolean, onLeft: () => void)
{
  const api = useApi();

  useEffect(() =>
  {
    if (!active)
    {
      return undefined;
    }

    let reported = false;

    function leave()
    {
      if (reported)
      {
        return;
      }

      reported = true;
      api.left(attemptId);
      onLeft();
    }

    function handleVisibilityChange()
    {
      if (document.visibilityState === 'hidden')
      {
        leave();
      }
    }

    document.addEventListener('visibilitychange', handleVisibilityChange);
    window.addEventListener('pagehide', leave);

    return () =>
    {
      document.removeEventListener('visibilitychange', handleVisibilityChange);
      window.removeEventListener('pagehide', leave);
    };
  }, [api, attemptId, active, onLeft]);
}
