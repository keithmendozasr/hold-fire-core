import { attemptResult, fakeApi } from '../../cypress/support/fakeApi.ts';
import Result from './Result.tsx';

describe('Result', () =>
{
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
});
