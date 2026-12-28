import { ApiError } from './api/http.ts';

/** Asks the browser for a new passkey, with the options the API made. */
export async function createPasskey(options: object)
{
  const credential = await navigator.credentials.create({
    publicKey: PublicKeyCredential.parseCreationOptionsFromJSON(options as PublicKeyCredentialCreationOptionsJSON),
  });

  return toJson(credential);
}

/** Asks the browser to answer with a passkey it already has. */
export async function getPasskey(options: object)
{
  const credential = await navigator.credentials.get({
    publicKey: PublicKeyCredential.parseRequestOptionsFromJSON(options as PublicKeyCredentialRequestOptionsJSON),
  });

  return toJson(credential);
}

function toJson(credential: Credential | null)
{
  if (!(credential instanceof PublicKeyCredential))
  {
    throw new DOMException('No passkey was given.', 'NotAllowedError');
  }

  return credential.toJSON();
}

/** What to say when a passkey step fails, or null when the reason is something else. */
export function passkeyFailureMessage(failure: unknown)
{
  if (failure instanceof ApiError)
  {
    return failure.code === 'PasskeyNotAccepted' ? 'That passkey was not accepted.' : null;
  }

  if (!(failure instanceof DOMException))
  {
    return null;
  }

  // The browser gives NotAllowedError for a cancel, a timeout and no passkey alike, so a page cannot tell which passkeys exist.
  switch (failure.name)
  {
    case 'NotAllowedError': return 'No passkey was used. Try again.';
    case 'InvalidStateError': return 'This device already has a passkey for your account.';
    case 'SecurityError': return 'Passkeys do not work at this address.';
    default: return null;
  }
}
