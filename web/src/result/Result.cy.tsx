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
});
