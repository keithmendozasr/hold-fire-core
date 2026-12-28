/** The pages that emailed links open (backend LinkAddresses). */
const linkPages = {
  '/sign-in': 'signIn',
  '/invitation': 'invitation',
  '/admin-invitation': 'adminInvitation',
  '/passkey-setup': 'passkeySetup',
} as const;

export type AccountLink = {
  kind: typeof linkPages[keyof typeof linkPages];
  token: string;
};

export function readLink({ pathname, hash }: Pick<Location, 'pathname' | 'hash'>): AccountLink | null
{
  const kind = Object.entries(linkPages).find(([path]) => path === pathname)?.[1];
  const token = hash.slice(1);

  return kind === undefined || token === '' ? null : { kind, token };
}

/** Takes the link out of the address bar, so its token is not left in the browser's history or a screenshot. */
export function takeLink()
{
  const link = readLink(window.location);

  if (window.location.pathname !== '/')
  {
    window.history.replaceState(null, '', '/');
  }

  return link;
}
