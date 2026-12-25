import { attemptResult, fakeApi } from '../cypress/support/fakeApi.ts';
import { ApiError } from './api/client.ts';
import App from './App.tsx';
import { readSubmittedAttempt, rememberSubmittedAttempt } from './result/submittedAttempt.ts';

describe('App', () =>
{
  const mount = (overrides: Parameters<typeof fakeApi>[0] = {}) => cy.mountWithApi(<App />, fakeApi(overrides));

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

    cy.contains('button', 'Sign in as a new trainee').click();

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
});
