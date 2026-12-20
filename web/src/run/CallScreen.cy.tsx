import { fakeApi } from '../../cypress/support/fakeApi.ts';
import CallScreen from './CallScreen.tsx';

describe('CallScreen', () =>
{
  beforeEach(() =>
  {
    cy.clock();

    cy.mountWithApi(
      <CallScreen
        attemptId="attempt-1"
        onCalled={cy.stub().as('onCalled')}
        onNoDecision={cy.stub().as('onNoDecision')}
        onFailed={cy.stub().as('onFailed')} />,
      fakeApi());
  });

  it('switches to the reason picker when the 5 seconds run out', () =>
  {
    cy.contains('button', 'Shoot').should('be.visible');
    cy.tick(4_999);
    cy.contains('legend', 'Why didn\'t you choose?').should('not.exist');

    cy.tick(1);

    cy.contains('legend', 'Why didn\'t you choose?').should('be.visible');
    cy.contains('button', 'Shoot').should('not.exist');
  });
});
