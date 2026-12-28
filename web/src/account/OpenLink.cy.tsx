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

  it('sends an admin to sign in once their passkey is ready', () =>
  {
    mount('adminInvitation');

    cy.get('#name').type('Sam Admin');
    cy.contains('button', 'Create a passkey').click();

    cy.get('@setUpPasskey').should('have.been.calledOnceWith', 'a-token', 'Sam Admin');
    cy.contains('h1', 'Your passkey is ready').should('be.visible');
    cy.contains('button', 'Go to sign-in').click();
    cy.get('@onSignIn').should('have.been.calledOnce');
  });

  it('keeps the link when the passkey prompt is cancelled', () =>
  {
    mount('passkeySetup', { setUpPasskey: cy.stub().rejects(new DOMException('Cancelled', 'NotAllowedError')) });

    cy.contains('button', 'Create a passkey').click();

    cy.contains('[role="alert"]', 'No passkey was used').should('be.visible');
    cy.contains('button', 'Create a passkey').should('be.enabled');
  });
});
