import { fakeApi, traineeSession } from '../../cypress/support/fakeApi.ts';
import { ApiError } from '../api/http.ts';
import Settings from './Settings.tsx';

// PRD 0002 T7, and what the rest of the settings screen shows.
describe('Settings', () =>
{
  const requested = { requestedAt: '2026-12-20T15:00:00Z' };

  const mount = (overrides: Parameters<typeof fakeApi>[0] = {}, session = traineeSession()) =>
    cy.mountWithApi(<Settings session={session} onSignedOut={cy.stub().as('onSignedOut')} />, fakeApi(overrides));

  it('asks for confirmation before it requests deletion, then says who carries it out and when', () =>
  {
    const getDeletionRequest = cy.stub();

    getDeletionRequest.onFirstCall().resolves({ requestedAt: null });
    getDeletionRequest.resolves(requested);
    mount({ getDeletionRequest });

    cy.contains('button', 'Ask for deletion').click();
    cy.contains('Ask us to delete your account?').should('be.visible');
    cy.get('@requestDeletion').should('not.have.been.called');

    cy.contains('button', 'Yes, delete my account').click();

    cy.get('@requestDeletion').should('have.been.calledOnce');
    cy.contains('[role="status"]', 'We received your request').should('contain.text', 'An admin will carry it out within 10 business days');
  });

  it('requests nothing when the trainee cancels', () =>
  {
    mount();

    cy.contains('button', 'Ask for deletion').click();
    cy.contains('button', 'Cancel').click();

    cy.contains('button', 'Ask for deletion').should('be.visible');
    cy.get('@requestDeletion').should('not.have.been.called');
  });

  it('lets a trainee withdraw a request', () =>
  {
    const getDeletionRequest = cy.stub();

    getDeletionRequest.onFirstCall().resolves(requested);
    getDeletionRequest.resolves({ requestedAt: null });
    mount({ getDeletionRequest });

    cy.contains('button', 'Keep my account').click();

    cy.get('@withdrawDeletion').should('have.been.calledOnce');
    cy.contains('button', 'Ask for deletion').should('be.visible');
  });

  it('removes a passkey and shows what is left', () =>
  {
    const passkey = { id: 'passkey-1', createdAt: '2026-12-01T15:00:00Z', lastUsedAt: null };
    const getPasskeys = cy.stub();

    getPasskeys.onFirstCall().resolves([passkey]);
    getPasskeys.resolves([]);
    mount({ getPasskeys });

    cy.contains('li', 'not used yet').contains('button', 'Remove').click();

    cy.get('@removePasskey').should('have.been.calledOnceWith', 'passkey-1');
    cy.contains('You have no passkeys yet').should('be.visible');
  });

  it('goes to sign-in when the session has ended', () =>
  {
    mount({ addPasskey: cy.stub().rejects(new ApiError(401, null)) });

    cy.contains('button', 'Add a passkey').click();

    cy.get('@onSignedOut').should('have.been.calledOnce');
  });

  it('keeps an admin who is training away from the account', () =>
  {
    mount({}, traineeSession({ role: 'Admin' }));

    cy.contains('sign in again as an admin').should('be.visible');
    cy.contains('button', 'Add a passkey').should('not.exist');
    cy.contains('button', 'Ask for deletion').should('not.exist');
  });
});
