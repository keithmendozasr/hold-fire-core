import { attemptResult, fakeApi, traineeSession } from '../cypress/support/fakeApi.ts';
import { ApiError } from './api/http.ts';
import App from './App.tsx';
import type { AccountLink } from './links.ts';
import { readSubmittedAttempt, rememberSubmittedAttempt } from './result/submittedAttempt.ts';

describe('App', () =>
{
  const mount = (overrides: Parameters<typeof fakeApi>[0] = {}, link: AccountLink | null = null) =>
    cy.mountWithApi(<App link={link} />, fakeApi(overrides));

  const expectRemembered = (attemptId: string | null) => cy.then(() => expect(readSubmittedAttempt()?.attemptId ?? null).to.equal(attemptId));

  beforeEach(() => localStorage.clear());

  it('comes back to the last submitted attempt, and forgets it once its result has been seen', () =>
  {
    rememberSubmittedAttempt({ attemptId: 'attempt-1', submittedAt: Date.now() });
    mount();

    cy.contains('.score', '4 out of 5').should('be.visible');
    expectRemembered('attempt-1');

    cy.contains('button', 'Back to the library').click();

    cy.contains('h1', 'Library').should('be.visible');
    expectRemembered(null);
  });

  it('still remembers an attempt that was not graded, so it can be graded later', () =>
  {
    const notGraded = attemptResult({ gradingStatus: 'NotGraded', score: null, feedback: null, canRetryGrading: true });

    rememberSubmittedAttempt({ attemptId: 'attempt-1', submittedAt: Date.now() });
    mount({ getResult: cy.stub().resolves(notGraded) });

    cy.contains('button', 'Back to the library').click();

    cy.contains('h1', 'Library').should('be.visible');
    expectRemembered('attempt-1');
  });

  it('lets a trainee leave at once when a remembered attempt has waited over 90 seconds', () =>
  {
    rememberSubmittedAttempt({ attemptId: 'attempt-1', submittedAt: Date.now() - 600_000 });
    mount({ getResult: cy.stub().resolves(attemptResult({ gradingStatus: 'Pending', score: null, feedback: null })) });

    cy.contains('button', 'Back to the library').click();

    cy.contains('h1', 'Library').should('be.visible');
    expectRemembered('attempt-1');
  });

  it('asks for sign-in without losing the attempt, then shows its result', () =>
  {
    const getResult = cy.stub();

    getResult.onFirstCall().rejects(new ApiError(401, null));
    getResult.resolves(attemptResult());
    rememberSubmittedAttempt({ attemptId: 'attempt-1', submittedAt: Date.now() });
    mount({ getResult });

    cy.contains('h1', 'Sign in').should('be.visible');
    expectRemembered('attempt-1');

    cy.contains('button', 'Sign in with a passkey').click();

    cy.contains('.score', '4 out of 5').should('be.visible');
  });

  it('says an answer has not arrived yet, and lets the trainee leave without ending the attempt', () =>
  {
    rememberSubmittedAttempt({ attemptId: 'attempt-1', submittedAt: Date.now() - 15_000 });
    mount({ getResult: cy.stub().rejects(new ApiError(404, null)) });

    cy.contains('[role="status"]', 'We have not received your answer yet').should('be.visible');
    cy.contains('button', 'Back to the library').click();

    cy.contains('h1', 'Library').should('be.visible');
    cy.get('@left').should('not.have.been.called');
    expectRemembered('attempt-1');
  });

  it('does not end a remembered attempt whose answer may still be on its way', () =>
  {
    const getResult = cy.stub();

    getResult.onFirstCall().rejects(new ApiError(404, null));
    getResult.resolves(attemptResult());
    rememberSubmittedAttempt({ attemptId: 'attempt-1', submittedAt: Date.now() - 15_000 });
    mount({ getResult });

    cy.contains('.score', '4 out of 5').should('be.visible');
    cy.get('@left').should('not.have.been.called');
  });

  it('says so when the remembered answer cannot be found, and ends the attempt', () =>
  {
    rememberSubmittedAttempt({ attemptId: 'attempt-1', submittedAt: Date.now() - 110_000 });
    mount({ getResult: cy.stub().rejects(new ApiError(404, null)) });

    cy.contains('h1', 'Your answer was not received').should('be.visible');
    cy.contains('may belong to another account').should('be.visible');
    cy.get('@left').should('have.been.calledOnceWith', 'attempt-1');
    expectRemembered(null);
  });

  it('opens the library when the browser blocks storage', () =>
  {
    cy.stub(Storage.prototype, 'getItem').throws(new DOMException('Blocked', 'SecurityError'));
    mount();

    cy.contains('h1', 'Library').should('be.visible');
  });

  it('shows the disclaimer once on the result screen', () =>
  {
    rememberSubmittedAttempt({ attemptId: 'attempt-1', submittedAt: Date.now() });
    mount();

    cy.contains('.score', '4 out of 5').should('be.visible');
    cy.get('p:contains("It is not legal advice")').should('have.length', 1);
  });

  it('says so when a lost submit never reached the server, and ends the attempt', () =>
  {
    const scheduling = {
      schedulingId: 'scheduling-1',
      scenarioId: 'scenario-1',
      releaseDate: '2026-12-20',
      done: false,
      canStart: true,
    };

    mount({
      getLibrary: cy.stub().resolves({
        currentCycle: scheduling,
        replaysOpen: false,
        scenarios: [{ scenarioId: 'scenario-1', title: 'A scenario', schedulings: [scheduling] }],
      }),
      ready: cy.stub().resolves({ imageUrl: '/attempts/attempt-1/image?t=token', displayTimeMs: 50 }),
      submitReasoning: cy.stub().rejects(new TypeError('Failed to fetch')),
      getResult: cy.stub().rejects(new ApiError(404, null)),
    });
    cy.contains('button', 'Take the next scenario').click();
    cy.contains('button', 'Ready').click();
    cy.contains('button', 'No Shoot').click();
    cy.get('textarea').type('His hands were empty and he stopped when I spoke.');
    cy.contains('button', 'Submit').click();

    cy.contains('h1', 'Your answer was not received', { timeout: 15_000 }).should('be.visible');
    cy.get('@left').should('have.been.calledOnceWith', 'attempt-1');
    expectRemembered(null);
  });

  it('asks a visitor to sign in', () =>
  {
    mount({ getSession: cy.stub().rejects(new ApiError(401, null)) });

    cy.contains('h1', 'Sign in').should('be.visible');
  });

  it('offers another try when the session cannot be loaded', () =>
  {
    const getSession = cy.stub();

    getSession.onFirstCall().rejects(new TypeError('Failed to fetch'));
    getSession.resolves(traineeSession());
    mount({ getSession });

    cy.contains('button', 'Try again').click();

    cy.contains('h1', 'Library').should('be.visible');
  });

  it('asks an admin how to continue before showing anything else', () =>
  {
    mount({ getSession: cy.stub().resolves(traineeSession({ role: 'Admin', mode: null })) });

    cy.contains('h1', 'How do you want to continue?').should('be.visible');
    cy.contains('button', 'As a trainee').click();

    cy.get('@chooseMode').should('have.been.calledOnceWith', 'Trainee');
    cy.contains('h1', 'Library').should('be.visible');
  });

  it('goes on with the choice an admin already made in another tab', () =>
  {
    const getSession = cy.stub();

    getSession.onFirstCall().resolves(traineeSession({ role: 'Admin', mode: null }));
    getSession.resolves(traineeSession({ role: 'Admin', mode: 'Trainee' }));
    mount({ getSession, chooseMode: cy.stub().rejects(new ApiError(409, { code: 'ModeAlreadyChosen' })) });

    cy.contains('button', 'As an admin').click();

    cy.contains('h1', 'Library').should('be.visible');
  });

  it('opens an emailed link even when someone is signed in, and offers a new trainee a passkey', () =>
  {
    mount({}, { kind: 'invitation', token: 'a-token' });

    cy.get('#name').type('Jo Trainee');
    cy.contains('button', 'Set up my account').click();

    cy.contains('h1', 'Sign in faster next time?').should('be.visible');
    cy.contains('button', 'Not now').click();

    cy.contains('h1', 'Library').should('be.visible');
    cy.get('@addPasskey').should('not.have.been.called');
  });

  it('signs out, and says so when it could not', () =>
  {
    const signOut = cy.stub();

    signOut.onFirstCall().rejects(new TypeError('Failed to fetch'));
    signOut.resolves();
    mount({ signOut });

    cy.contains('button', 'Sign out').click();
    cy.contains('[role="alert"]', 'You are still signed in').should('be.visible');

    cy.contains('button', 'Sign out').click();
    cy.contains('h1', 'Sign in').should('be.visible');
  });
});
