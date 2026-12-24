import { attemptResult, fakeApi } from '../../cypress/support/fakeApi.ts';
import { ApiError } from '../api/client.ts';
import Result from './Result.tsx';

// The page replaces an image that fails to load with a message, so the image has to load for real.
const pixel = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==';

describe('Result', () =>
{
  beforeEach(() =>
    cy.intercept('/api/attempts/*/result/image', { headers: { 'Content-Type': 'image/png' }, body: Cypress.Buffer.from(pixel, 'base64').buffer }));

  const mount = (overrides: Parameters<typeof fakeApi>[0] = {}) =>
    cy.mountWithApi(
      <Result
        attemptId="attempt-1"
        waitingSince={Date.now()}
        onMissing={cy.stub().as('onMissing')}
        onSignedOut={cy.stub().as('onSignedOut')}
        onExit={cy.stub().as('onExit')} />,
      fakeApi(overrides));

  const resolvesTo = (overrides: Parameters<typeof attemptResult>[0]) => cy.stub().as('result').resolves(attemptResult(overrides));

  it('shows the score, the feedback and the image for a graded call', () =>
  {
    mount({ getResult: resolvesTo({ score: 4, feedback: 'You read his empty hands.' }) });

    cy.contains('h1', 'Your result').should('be.visible').and('be.focused');
    cy.contains('.score', '4 out of 5').should('be.visible');
    cy.contains('You read his empty hands.').should('be.visible');
    cy.get('img').should('have.attr', 'src', '/api/attempts/attempt-1/result/image');
  });

  it('shows a score of 0', () =>
  {
    mount({ getResult: resolvesTo({ score: 0 }) });

    cy.contains('.score', '0 out of 5').should('be.visible');
  });

  it('does not show covered or missed points, even if the API sent them', () =>
  {
    const withPoints = { ...attemptResult(), pointsCovered: ['Empty hands'], pointsMissed: ['The lit church'] };

    mount({ getResult: cy.stub().resolves(withPoints) });

    cy.contains('h1', 'Your result').should('be.visible');
    cy.contains('Empty hands').should('not.exist');
    cy.contains('The lit church').should('not.exist');
  });

  const states: [string, Parameters<typeof attemptResult>[0]][] = [
    ['a graded call', {}],
    ['a call that was not graded', { gradingStatus: 'NotGraded', score: null, feedback: null, canRetryGrading: true }],
    ['a no decision with feedback', { decision: null, score: null }],
    ['a no decision with no grader call', { gradingStatus: 'NotRequired', decision: null, score: null, feedback: null }],
    ['an attempt still being graded', { gradingStatus: 'Pending', score: null, feedback: null }],
  ];

  for (const [name, overrides] of states)
  {
    it(`shows the disclaimer for ${name}`, () =>
    {
      mount({ getResult: resolvesTo(overrides) });

      cy.get('h1').should('be.visible');
      cy.get('@result').should('have.been.called');
      cy.contains('It is not legal advice').should('be.visible');
    });
  }

  const notGraded = { gradingStatus: 'NotGraded', score: null, feedback: null, canRetryGrading: true } as const;

  it('offers a grading retry when not graded, and shows its result', () =>
  {
    mount({ getResult: resolvesTo(notGraded) });

    cy.contains('h1', 'Not graded').should('be.visible');
    cy.get('.score').should('not.exist');

    cy.contains('button', 'Try grading again').click();

    cy.get('@retryGrading').should('have.been.calledOnceWith', 'attempt-1');
    cy.contains('.score', '4 out of 5').should('be.visible');
  });

  it('shows the wait state while a retry runs', () =>
  {
    mount({ getResult: resolvesTo(notGraded), retryGrading: cy.stub().returns(new Promise(() => {})) });

    cy.contains('button', 'Try grading again').click();

    cy.contains('h1', 'Grading your answer').should('be.visible');
    cy.get('@result').should('have.been.calledOnce');
  });

  it('offers no retry once today\'s retries are used', () =>
  {
    mount({ getResult: resolvesTo({ ...notGraded, canRetryGrading: false }) });

    cy.contains('You have used today\'s grading retries.').should('be.visible');
    cy.contains('button', 'Try grading again').should('not.exist');
  });

  it('explains a retry refused for the daily limit and refreshes the result', () =>
  {
    const getResult = cy.stub().as('result');

    getResult.onFirstCall().resolves(attemptResult(notGraded));
    getResult.resolves(attemptResult({ ...notGraded, canRetryGrading: false }));
    mount({ getResult, retryGrading: cy.stub().rejects(new ApiError(429, { code: 'GradingRetryLimitReached' })) });

    cy.contains('button', 'Try grading again').click();

    cy.get('[role="alert"]').should('contain.text', 'today\'s grading retries');
    cy.contains('h1', 'Not graded').should('be.visible');
    cy.contains('button', 'Try grading again').should('not.exist');
  });

  it('explains a retry refused because the attempt is graded and shows the grade', () =>
  {
    const getResult = cy.stub().as('result');

    getResult.onFirstCall().resolves(attemptResult(notGraded));
    getResult.resolves(attemptResult());
    mount({ getResult, retryGrading: cy.stub().rejects(new ApiError(409, { code: 'GradingNotRetryable' })) });

    cy.contains('button', 'Try grading again').click();

    cy.get('[role="alert"]').should('contain.text', 'already graded');
    cy.contains('.score', '4 out of 5').should('be.visible');
  });

  it('keeps the attempt unsettled when the trainee leaves without a grade', () =>
  {
    mount({ getResult: resolvesTo(notGraded) });

    cy.contains('button', 'Back to the library').click();

    cy.get('@onExit').should('have.been.calledOnceWith', false);
  });

  const noDecision = { decision: null, score: null, feedback: null } as const;
  const reasonResponses: [string, Parameters<typeof attemptResult>[0], string][] = [
    ['feedback, for scene reading, cue interpretation, hesitation and Other', { ...noDecision, feedback: 'Look at his hands first.' }, 'Look at his hands first.'],
    ['questions, for fear of error', { ...noDecision, questions: ['What was in his hand?', 'How fast was he moving?'] }, 'What was in his hand?'],
    ['only the no-call note, for pace and distraction', { ...noDecision, gradingStatus: 'NotRequired' }, 'You did not make a call in time'],
  ];

  for (const [name, overrides, expected] of reasonResponses)
  {
    it(`answers a no decision with ${name}, with the image and no score`, () =>
    {
      mount({ getResult: resolvesTo(overrides) });

      cy.contains('h1', 'No call made').should('be.visible');
      cy.contains(expected).should('be.visible');
      cy.get('img').should('have.attr', 'src', '/api/attempts/attempt-1/result/image');
      cy.get('.score').should('not.exist');
    });
  }

  it('asks again every 2 seconds, one request at a time, until the result is ready', () =>
  {
    const getResult = cy.stub().as('result');
    let answerSecond: (result: ReturnType<typeof attemptResult>) => void = () => {};

    getResult.onFirstCall().resolves(attemptResult({ gradingStatus: 'Pending', score: null, feedback: null }));
    getResult.onSecondCall().returns(new Promise((resolve) => { answerSecond = resolve; }));
    cy.clock();
    mount({ getResult });

    cy.contains('h1', 'Grading your answer').should('be.visible').and('be.focused');
    cy.get('@result').should('have.been.calledOnce');
    cy.tick(1_999);
    cy.get('@result').should('have.been.calledOnce');
    cy.tick(1);
    cy.get('@result').should('have.been.calledTwice');

    cy.tick(10_000);
    cy.get('@result').should('have.been.calledTwice');

    cy.then(() => answerSecond(attemptResult()));
    cy.contains('.score', '4 out of 5').should('be.visible');
    cy.tick(10_000);
    cy.get('@result').should('have.been.calledTwice');
  });

  it('keeps asking when the connection drops', () =>
  {
    const getResult = cy.stub().as('result');

    getResult.onFirstCall().rejects(new TypeError('Failed to fetch'));
    getResult.resolves(attemptResult());
    cy.clock();
    mount({ getResult });

    cy.get('@result').should('have.been.calledOnce');
    cy.tick(2_000);

    cy.contains('.score', '4 out of 5').should('be.visible');
  });

  it('says so after 90 seconds, and lets the trainee leave and come back later', () =>
  {
    cy.clock();
    mount({ getResult: resolvesTo({ gradingStatus: 'Pending', score: null, feedback: null }) });

    cy.contains('h1', 'Grading your answer').should('be.visible');
    cy.tick(89_999);
    cy.contains('longer than usual').should('not.exist');
    cy.tick(1);

    cy.contains('[role="status"]', 'longer than usual').should('be.visible');
    cy.contains('button', 'Back to the library').click();
    cy.get('@onExit').should('have.been.calledOnceWith', false);
  });

  it('stops asking once it is gone from the page', () =>
  {
    cy.clock();
    mount({ getResult: resolvesTo({ gradingStatus: 'Pending', score: null, feedback: null }) });
    cy.get('@result').should('have.been.calledOnce');

    cy.mount(<p>Another screen</p>);
    cy.contains('Another screen').should('be.visible');
    cy.tick(10_000);

    cy.get('@result').should('have.been.calledOnce');
  });

  it('reports an attempt the server does not know', () =>
  {
    mount({ getResult: cy.stub().rejects(new ApiError(404, null)) });
    cy.get('@onMissing').should('have.been.calledOnce');
  });

  it('reports a session that ended', () =>
  {
    mount({ getResult: cy.stub().rejects(new ApiError(401, null)) });
    cy.get('@onSignedOut').should('have.been.calledOnce');
  });
});
