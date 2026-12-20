import { fakeApi } from '../../cypress/support/fakeApi.ts';
import CallScreen from './CallScreen.tsx';

describe('CallScreen', () =>
{
  const runOut = () =>
  {
    cy.contains('button', 'Shoot').should('be.visible');
    cy.tick(5_000);
  };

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

  it('shows the Other text box only when Other is picked', () =>
  {
    runOut();
    cy.get('textarea').should('not.exist');

    cy.contains('label', 'I knew what to do but couldn\'t commit.').click();
    cy.get('textarea').should('not.exist');

    cy.contains('label', 'Other').click();
    cy.get('textarea').should('be.visible');
  });

  it('submits a picked reason as the no-decision, with no reasoning step', () =>
  {
    runOut();
    cy.contains('label', 'I ran out of time while still thinking it through.').click();

    cy.contains('button', 'Submit').click();

    cy.get('@submitNoDecision').should('have.been.calledOnceWith', 'attempt-1', 'Pace', null);
    cy.get('@onNoDecision').should('have.been.calledOnceWith', 'Pace');
    cy.get('@onCalled').should('not.have.been.called');
  });

  it('submits Other with its text', () =>
  {
    runOut();
    cy.contains('label', 'Other').click();
    cy.get('textarea').type('The light changed and I lost track.');

    cy.contains('button', 'Submit').click();

    cy.get('@submitNoDecision').should('have.been.calledOnceWith', 'attempt-1', 'Other', 'The light changed and I lost track.');
    cy.get('@onNoDecision').should('have.been.calledOnceWith', 'Other');
  });
});
