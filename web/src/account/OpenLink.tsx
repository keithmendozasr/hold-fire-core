import { useState, type SubmitEvent } from 'react';
import type { Session } from '../api/accounts.ts';
import { useApi } from '../api/ApiContext.ts';
import { ApiError } from '../api/http.ts';
import ErrorMessage from '../ErrorMessage.tsx';
import type { AccountLink } from '../links.ts';
import ScreenHeading from '../result/ScreenHeading.tsx';
import { useAction } from '../useAction.ts';
import LinkExpired from './LinkExpired.tsx';

const nameMaxLength = 100;

const pages: Record<AccountLink['kind'], { heading: string; text: string; action: string }> = {
  signIn: {
    heading: 'Sign in',
    text: 'This signs you in on this browser.',
    action: 'Sign in',
  },
  invitation: {
    heading: 'Set up your account',
    text: 'Tell us your name, and you are ready to train.',
    action: 'Set up my account',
  },
  adminInvitation: {
    heading: 'Set up your admin account',
    text: 'You sign in with a passkey: your fingerprint, face, screen lock or security key. Give your name, then create one.',
    action: 'Create a passkey',
  },
  passkeySetup: {
    heading: 'Set up a passkey',
    text: 'You sign in with a passkey: your fingerprint, face, screen lock or security key.',
    action: 'Create a passkey',
  },
};

type OpenLinkProps = {
  link: AccountLink;
  onSignedIn: (session: Session, invited: boolean) => void;
  onSignIn: () => void;
};

/** Waits for a click before it uses the link, so a mail scanner that opens the page does not use it up (ADR 0005). */
export default function OpenLink({ link, onSignedIn, onSignIn }: OpenLinkProps)
{
  const api = useApi();
  const open = useAction({ messages: { NameNotValid: 'Give a name of up to 100 characters.' } });
  const [name, setName] = useState('');
  const [step, setStep] = useState<'ready' | 'expired' | 'passkeyReady'>('ready');
  const page = pages[link.kind];
  const asksName = link.kind === 'invitation' || link.kind === 'adminInvitation';
  const forAdmin = link.kind === 'adminInvitation' || link.kind === 'passkeySetup';

  async function followLink()
  {
    switch (link.kind)
    {
      case 'signIn':
        onSignedIn(await api.signInWithLink(link.token), false);
        break;
      case 'invitation':
        onSignedIn(await api.acceptInvitation(link.token, name), true);
        break;
      case 'adminInvitation':
      case 'passkeySetup':
        await api.setUpPasskey(link.token, asksName ? name : null);
        setStep('passkeyReady');
        break;
    }
  }

  function submit(event: SubmitEvent)
  {
    event.preventDefault();
    open.run(async () =>
    {
      try
      {
        await followLink();
      }
      catch (failure)
      {
        if (!(failure instanceof ApiError && failure.code === 'LinkNotValid'))
        {
          throw failure;
        }

        setStep('expired');
      }
    });
  }

  if (step === 'expired')
  {
    return <LinkExpired forAdmin={forAdmin} onSignIn={onSignIn} />;
  }

  if (step === 'passkeyReady')
  {
    return (
      <section>
        <ScreenHeading>Your passkey is ready</ScreenHeading>
        <p>Sign in with it to continue.</p>
        <button type="button" className="button primary" onClick={onSignIn}>Go to sign-in</button>
      </section>
    );
  }

  return (
    <section>
      <ScreenHeading>{page.heading}</ScreenHeading>
      <p>{page.text}</p>
      <form onSubmit={submit}>
        {asksName && (
          <div className="field">
            <label htmlFor="name">Your name</label>
            <input
              id="name"
              autoComplete="name"
              required
              maxLength={nameMaxLength}
              value={name}
              onChange={(event) => setName(event.target.value)} />
          </div>
        )}
        <button type="submit" className="button primary" disabled={open.busy}>{page.action}</button>
        <ErrorMessage>{open.error}</ErrorMessage>
      </form>
    </section>
  );
}
