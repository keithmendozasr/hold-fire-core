import { adminAccount, fakeApi, traineeSession } from '../../cypress/support/fakeApi.ts';
import type { Session } from '../api/accounts.ts';
import { ApiError } from '../api/http.ts';
import AdminConsole from './AdminConsole.tsx';

describe('AdminConsole', () =>
{
  const adminSession = (overrides: Partial<Session> = {}) =>
    traineeSession({ role: 'Admin', mode: 'Admin', email: 'sam@holdfire.app', ...overrides });

  const mount = (overrides: Parameters<typeof fakeApi>[0] = {}, session = adminSession()) =>
    cy.mountWithApi(<AdminConsole session={session} onSignedOut={cy.stub().as('onSignedOut')} />, fakeApi(overrides));

  it('invites a trainee, and says so when the invitation could not be sent', () =>
  {
    mount({
      createAccount: cy.stub().as('create').resolves({ account: adminAccount({ email: 'new@example.com' }), emailSent: false }),
    });

    cy.get('#new-role').should('not.exist');
    cy.get('#new-email').type('new@example.com');
    cy.contains('button', 'Send the invitation').click();

    cy.get('@create').should('have.been.calledOnceWith', 'new@example.com', 'Trainee');
    cy.contains('[role="status"]', 'its invitation could not be sent').should('be.visible');
  });

  it('says why an account was not created', () =>
  {
    mount({ createAccount: cy.stub().rejects(new ApiError(409, { code: 'EmailInUse' })) });

    cy.get('#new-email').type('jo@example.com');
    cy.contains('button', 'Send the invitation').click();

    cy.contains('[role="alert"]', 'An account already has that email address').should('be.visible');
  });
});
