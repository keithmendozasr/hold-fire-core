import { readLink } from './links.ts';

describe('readLink', () =>
{
  const pages: [string, string][] = [
    ['/sign-in', 'signIn'],
    ['/invitation', 'invitation'],
    ['/admin-invitation', 'adminInvitation'],
    ['/passkey-setup', 'passkeySetup'],
  ];

  it('knows each page that an email links to', () =>
  {
    for (const [pathname, kind] of pages)
    {
      expect(readLink({ pathname, hash: '#a-token_1' })).to.deep.equal({ kind, token: 'a-token_1' });
    }
  });

  it('sees no link without a token or on another page', () =>
  {
    expect(readLink({ pathname: '/sign-in', hash: '' })).to.equal(null);
    expect(readLink({ pathname: '/', hash: '#a-token' })).to.equal(null);
  });
});
