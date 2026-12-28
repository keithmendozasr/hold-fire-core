import ScreenHeading from '../result/ScreenHeading.tsx';
import LinkRequest from './LinkRequest.tsx';

type LinkExpiredProps = {
  /** An admin cannot ask for their own link; only a super-admin can send one (ADR 0005). */
  forAdmin: boolean;

  onSignIn: () => void;
};

export default function LinkExpired({ forAdmin, onSignIn }: LinkExpiredProps)
{
  return (
    <section>
      <ScreenHeading>This link no longer works</ScreenHeading>
      <p>It has expired, was already used, or a newer one has replaced it.</p>
      {forAdmin
        ? <p>Ask a super-admin to send you a new one.</p>
        : <LinkRequest />}
      <button type="button" className="button alternative" onClick={onSignIn}>Go to sign-in</button>
    </section>
  );
}
