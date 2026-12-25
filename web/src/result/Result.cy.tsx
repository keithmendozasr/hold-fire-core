import { attemptResult, fakeApi } from '../../cypress/support/fakeApi.ts';
import { ApiError } from '../api/client.ts';
import Result from './Result.tsx';

describe('Result', () =>
{
  const mount = (overrides: Parameters<typeof fakeApi>[0] = {}, waitingSince = Date.now()) =>
    cy.mountWithApi(
      <Result
        attemptId="attempt-1"
        waitingSince={waitingSince}
        submitGraceMs={10_000}
        onMissing={cy.stub().as('onMissing')}
        onSignedOut={cy.stub().as('onSignedOut')}
        onExit={cy.stub().as('onExit')} />,
      fakeApi(overrides));

  const expectReviewImage = () =>
  {
    cy.get('@imageSrc').should('have.been.calledWith', '/attempts/attempt-1/result/image');
    cy.get<HTMLImageElement>('img').should(($image) => expect($image[0].naturalWidth).to.be.greaterThan(0));
  };

  const resolvesTo = (overrides: Parameters<typeof attemptResult>[0]) => cy.stub().as('result').resolves(attemptResult(overrides));

  it('shows the score, the feedback and the image for a graded call', () =>
  {
    mount({ getResult: resolvesTo({ score: 4, feedback: 'You read his empty hands.' }) });

    cy.contains('h1', 'Your result').should('be.visible').and('be.focused');
    cy.contains('.score', '4 out of 5').should('be.visible');
    cy.contains('You read his empty hands.').should('be.visible');
    expectReviewImage();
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

    cy.contains('h1', 'Preparing your result').should('be.visible');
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
  const withFeedback = { ...noDecision, feedback: 'Look at his hands first.' };
  const withQuestions = { ...noDecision, questions: ['What was in his hand?', 'How fast was he moving?'] };
  const withNoteOnly = { ...noDecision, gradingStatus: 'NotRequired' } as const;
  const reasonResponses: [string, Parameters<typeof attemptResult>[0], string][] = [
    ['SceneReading', withFeedback, 'Look at his hands first.'],
    ['CueInterpretation', withFeedback, 'Look at his hands first.'],
    ['Hesitation', withFeedback, 'Look at his hands first.'],
    ['Other', withFeedback, 'Look at his hands first.'],
    ['FearOfError', withQuestions, 'What was in his hand?'],
    ['Pace', withNoteOnly, 'You did not make a call in time'],
    ['Distraction', withNoteOnly, 'You did not make a call in time'],
  ];

  for (const [reason, overrides, expected] of reasonResponses)
  {
    it(`answers a no decision for ${reason}, with the image and no score`, () =>
    {
      mount({ getResult: resolvesTo(overrides) });

      cy.contains('h1', 'No call made').should('be.visible');
      cy.contains(expected).should('be.visible');
      expectReviewImage();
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

    cy.contains('h1', 'Preparing your result').should('be.visible').and('be.focused');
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

    cy.contains('h1', 'Preparing your result').should('be.visible');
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

  it('asks again when a submit that was just sent is not stored yet', () =>
  {
    const getResult = cy.stub();

    getResult.onFirstCall().rejects(new ApiError(404, null));
    getResult.resolves(attemptResult());
    mount({ getResult });

    cy.contains('.score', '4 out of 5').should('be.visible');
    cy.get('@onMissing').should('not.have.been.called');
  });

  it('stops saying the answer has not arrived once it can no longer tell', () =>
  {
    const getResult = cy.stub();

    getResult.onFirstCall().rejects(new ApiError(404, null));
    getResult.rejects(new TypeError('Failed to fetch'));
    mount({ getResult });

    cy.contains('We have not received your answer yet').should('be.visible');
    cy.contains('We have not received your answer yet').should('not.exist');
    cy.contains('h1', 'Preparing your result').should('be.visible');
  });

  it('reports an attempt still unknown 10 seconds after it was sent', () =>
  {
    mount({ getResult: cy.stub().rejects(new ApiError(404, null)) }, Date.now() - 10_000);
    cy.get('@onMissing').should('have.been.calledOnce');
  });

  it('offers to load a result again after an unexpected error', () =>
  {
    const getResult = cy.stub();

    getResult.onFirstCall().rejects(new Error('Unexpected reply'));
    getResult.resolves(attemptResult());
    mount({ getResult });

    cy.contains('[role="alert"]', 'could not be loaded').should('be.visible');
    cy.contains('button', 'Try again').click();

    cy.contains('.score', '4 out of 5').should('be.visible');
  });

  it('keeps the attempt unsettled when its result could not be loaded', () =>
  {
    mount({ getResult: cy.stub().rejects(new Error('Unexpected reply')) });

    cy.contains('button', 'Back to the library').click();

    cy.get('@onExit').should('have.been.calledOnceWith', false);
  });

  it('reports a session that ended', () =>
  {
    mount({ getResult: cy.stub().rejects(new ApiError(401, null)) });
    cy.get('@onSignedOut').should('have.been.calledOnce');
  });
});
