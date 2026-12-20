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
});
