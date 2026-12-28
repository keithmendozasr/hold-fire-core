import { fakeApi } from '../../cypress/support/fakeApi.ts';
import type { AccountLink } from '../links.ts';
import OpenLink from './OpenLink.tsx';

describe('OpenLink', () =>
{
  const mount = (kind: AccountLink['kind'], overrides: Parameters<typeof fakeApi>[0] = {}) =>
    cy.mountWithApi(
      <OpenLink link={{ kind, token: 'a-token' }} onSignedIn={cy.stub().as('onSignedIn')} onSignIn={cy.stub().as('onSignIn')} />,
      fakeApi(overrides));

  it('uses a sign-in link only when asked to', () =>
  {
    mount('signIn');

    cy.contains('h1', 'Sign in').should('be.visible');
    cy.get('@signInWithLink').should('not.have.been.called');

    cy.contains('button', 'Sign in').click();

    cy.get('@signInWithLink').should('have.been.calledOnceWith', 'a-token');
    cy.get('@onSignedIn').should('have.been.calledOnce');
  });
});
