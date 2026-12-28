import { useCallback, useEffect, useState } from 'react';
import ChooseMode from './account/ChooseMode.tsx';
import MyPasskeys from './account/MyPasskeys.tsx';
import OpenLink from './account/OpenLink.tsx';
import PasskeyOffer from './account/PasskeyOffer.tsx';
import SignIn from './account/SignIn.tsx';
import SignOutButton from './account/SignOutButton.tsx';
import type { Session } from './api/accounts.ts';
import { useApi } from './api/ApiContext.ts';
import { ApiError } from './api/http.ts';
import type { AccountLink } from './links.ts';
import Page from './Page.tsx';
import ScreenHeading from './result/ScreenHeading.tsx';
import Training from './Training.tsx';

type Stage =
  | { name: 'loading' }
  | { name: 'failed' }
  | { name: 'link'; link: AccountLink }
  | { name: 'signIn' }
  | { name: 'passkeyOffer'; session: Session }
  | { name: 'signedIn'; session: Session };

type AppProps = {
  /** The emailed link this page was opened from. It comes first, even when someone is already signed in. */
  link: AccountLink | null;
};

export default function App({ link }: AppProps)
{
  const api = useApi();
  const [stage, setStage] = useState<Stage>(link === null ? { name: 'loading' } : { name: 'link', link });
  const showSignIn = useCallback(() => setStage({ name: 'signIn' }), []);
  const showSignedIn = useCallback((session: Session) => setStage({ name: 'signedIn', session }), []);
  const loading = stage.name === 'loading';

  useEffect(() =>
  {
    if (!loading)
    {
      return;
    }

    let ignore = false;

    api.getSession()
      .then((session): Stage => ({ name: 'signedIn', session }))
      .catch((failure): Stage =>
        failure instanceof ApiError && failure.status === 401 ? { name: 'signIn' } : { name: 'failed' })
      .then((next) =>
      {
        if (!ignore)
        {
          setStage(next);
        }
      });

    return () =>
    {
      ignore = true;
    };
  }, [api, loading]);

  switch (stage.name)
  {
    case 'loading':
      return <Page><p className="muted">Loading…</p></Page>;
    case 'failed':
      return (
        <Page>
          <ScreenHeading>Hold Fire could not be reached</ScreenHeading>
          <p>Check your connection, then try again.</p>
          <button type="button" className="button primary" onClick={() => setStage({ name: 'loading' })}>Try again</button>
        </Page>
      );
    case 'link':
      return (
        <Page>
          <OpenLink
            link={stage.link}
            onSignedIn={(session, invited) =>
              setStage(invited ? { name: 'passkeyOffer', session } : { name: 'signedIn', session })}
            onSignIn={showSignIn} />
        </Page>
      );
    case 'signIn':
      return <Page><SignIn onSignedIn={showSignedIn} /></Page>;
    case 'passkeyOffer':
      return <Page><PasskeyOffer onDone={() => showSignedIn(stage.session)} onSignedOut={showSignIn} /></Page>;
    case 'signedIn':
      break;
  }

  switch (stage.session.mode)
  {
    case null:
      return (
        <Page nav={<nav aria-label="Account"><SignOutButton onSignedOut={showSignIn} /></nav>}>
          <ChooseMode onChosen={showSignedIn} onSignedOut={showSignIn} />
        </Page>
      );
    case 'Trainee':
      return <Training session={stage.session} onSignedOut={showSignIn} />;
    case 'Admin':
      return (
        <Page nav={<nav aria-label="Account"><SignOutButton onSignedOut={showSignIn} /></nav>}>
          <ScreenHeading>Admin console</ScreenHeading>
          <MyPasskeys onSignedOut={showSignIn} />
        </Page>
      );
  }
}
