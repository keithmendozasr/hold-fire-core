import { fakeApi } from '../../cypress/support/fakeApi.ts';
import { ApiError } from '../api/http.ts';
import SignIn from './SignIn.tsx';

describe('SignIn', () =>
{
  const mount = (overrides: Parameters<typeof fakeApi>[0] = {}) =>
    cy.mountWithApi(<SignIn onSignedIn={cy.stub().as('onSignedIn')} />, fakeApi(overrides));

  it('does not say whether the address has an account', () =>
  {
    mount();

    cy.get('#email').type('jo@example.com');
    cy.contains('button', 'Email me a sign-in link').click();

    cy.contains('[role="status"]', 'If jo@example.com has an account, an email is on its way').should('be.visible');
  });

  it('says to wait after too many tries', () =>
  {
    mount({ requestSignInLink: cy.stub().rejects(new ApiError(429, null)) });

    cy.get('#email').type('jo@example.com');
    cy.contains('button', 'Email me a sign-in link').click();

    cy.contains('[role="alert"]', 'Too many tries').should('be.visible');
  });

  it('signs in with a passkey after one that was not accepted', () =>
  {
    const signInWithPasskey = cy.stub();

    signInWithPasskey.onFirstCall().rejects(new ApiError(400, { code: 'PasskeyNotAccepted' }));
    signInWithPasskey.resolves({});
    mount({ signInWithPasskey });

    cy.contains('button', 'Sign in with a passkey').click();
    cy.contains('[role="alert"]', 'That passkey was not accepted').should('be.visible');

    cy.contains('button', 'Sign in with a passkey').click();
    cy.get('@onSignedIn').should('have.been.calledOnce');
  });
});
