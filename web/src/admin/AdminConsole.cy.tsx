import { adminAccount, fakeApi, pageOf, traineeSession } from '../../cypress/support/fakeApi.ts';
import type { Session } from '../api/accounts.ts';
import type { AdminAttempt, AuditEntry } from '../api/admin.ts';
import { ApiError } from '../api/http.ts';
import AdminConsole from './AdminConsole.tsx';

describe('AdminConsole', () =>
{
  const attempt: AdminAttempt = {
    id: 'attempt-1',
    scenarioTitle: 'Parking lot',
    kind: 'Scheduled',
    state: 'Submitted',
    startedAt: '2026-12-20T15:00:00Z',
    decision: 'NoShoot',
    noDecisionReason: null,
    gradingStatus: 'Graded',
    score: 4,
  };

  const adminSession = (overrides: Partial<Session> = {}) =>
    traineeSession({ role: 'Admin', mode: 'Admin', email: 'sam@holdfire.app', ...overrides });

  const mount = (overrides: Parameters<typeof fakeApi>[0] = {}, session = adminSession()) =>
    cy.mountWithApi(<AdminConsole session={session} onSignedOut={cy.stub().as('onSignedOut')} />, fakeApi(overrides));

  const openUser = () => cy.contains('button', 'Jo Trainee').click();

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

  it('asks before it disables an account', () =>
  {
    mount();
    openUser();

    cy.contains('button', 'Disable').click();
    cy.get('@disableAccount').should('not.have.been.called');
    cy.contains('button', 'Yes, disable it').click();

    cy.get('@disableAccount').should('have.been.calledOnceWith', 'account-2');
    cy.contains('[role="status"]', 'The account is disabled').should('be.visible');
  });

  it('offers a trainee\'s deletion only once they have asked for it', () =>
  {
    mount();
    openUser();

    cy.contains('button', 'Disable').should('be.visible');
    cy.contains('button', 'Delete the account').should('not.exist');
  });

  it('carries out a deletion from the list of requests', () =>
  {
    const waiting = adminAccount({ deletionRequestedAt: '2026-12-20T15:00:00Z' });

    mount({ getDeletionRequests: cy.stub().resolves(pageOf(waiting)), getAccount: cy.stub().resolves(waiting) });

    cy.contains('button', 'Deletion requests').click();
    openUser();
    cy.contains('button', 'Delete the account').click();
    cy.contains('button', 'Yes, delete it').click();

    cy.get('@deleteAccount').should('have.been.calledOnceWith', 'account-2');
    cy.contains('h1', 'Account deleted').should('be.visible');
  });

  it('leaves admin accounts to super-admins', () =>
  {
    mount({ getAccount: cy.stub().resolves(adminAccount({ role: 'Admin', email: 'jo@holdfire.app' })) });
    openUser();

    cy.contains('Only a super-admin can change an admin account').should('be.visible');
    cy.contains('button', 'Disable').should('not.exist');
  });

  it('offers a super-admin what only they can do', () =>
  {
    mount(
      { getAccount: cy.stub().resolves(adminAccount({ role: 'Admin', email: 'jo@holdfire.app' })) },
      adminSession({ role: 'SuperAdmin', canReadReasoning: true }));
    openUser();

    cy.contains('button', 'Let them read answers').click();
    cy.get('@setReasoningPermission').should('have.been.calledOnceWith', 'account-2', true);

    cy.contains('button', 'Make trainee').click();
    cy.contains('button', 'Yes, change the role').click();
    cy.get('@changeRole').should('have.been.calledOnceWith', 'account-2', 'Trainee');

    cy.contains('button', 'Send a passkey setup link').should('be.visible');
  });

  it('shows an answer only after a reason, and asks again the next time', () =>
  {
    mount({ getAttempts: cy.stub().resolves(pageOf(attempt)) }, adminSession({ canReadReasoning: true }));
    openUser();

    cy.contains('li', 'Parking lot').should('contain.text', 'No Shoot, 4 out of 5');
    cy.contains('button', 'Read the answer').click();
    cy.contains('His hands were empty.').should('not.exist');
    cy.get('textarea').type('Checking a grade');
    cy.contains('button', /^Read$/).click();

    cy.get('@readAttemptText').should('have.been.calledOnceWith', 'attempt-1', 'Checking a grade');
    cy.contains('His hands were empty.').should('be.visible');

    cy.contains('button', 'Hide').click();
    cy.contains('button', 'Read the answer').click();
    cy.get('textarea').should('have.value', '');
  });

  it('offers no answers to an admin without the permission', () =>
  {
    mount({ getAttempts: cy.stub().resolves(pageOf(attempt)) });
    openUser();

    cy.contains('li', 'Parking lot').should('be.visible');
    cy.contains('button', 'Read the answer').should('not.exist');
  });

  it('lists what admins did, and pages through it', () =>
  {
    const entry: AuditEntry = {
      id: 'entry-1',
      at: '2026-12-20T15:00:00Z',
      actorAccountId: 'account-1',
      actorEmail: 'sam@holdfire.app',
      action: 'ReasoningRead',
      targetKind: 'Attempt',
      targetId: 'attempt-1',
      role: null,
      reason: 'Checking a grade',
    };

    mount({ getAuditLog: cy.stub().as('loadLog').resolves({ ...pageOf(entry), total: 60 }) });

    cy.contains('button', 'Audit log').click();
    cy.contains('li', 'Read a trainee\'s text').should('contain.text', 'sam@holdfire.app').and('contain.text', 'Checking a grade');
    cy.contains('button', 'Previous').should('be.disabled');
    cy.contains('button', 'Next').click();

    cy.get('@loadLog').should('have.been.calledWith', 2);
  });
});
