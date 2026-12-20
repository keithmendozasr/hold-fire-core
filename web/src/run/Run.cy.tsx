import { fakeApi } from '../../cypress/support/fakeApi.ts';
import Run from './Run.tsx';

describe('Run', () =>
{
  beforeEach(() =>
  {
    cy.mountWithApi(
      <Run attempt={{ id: 'attempt-1', contextText: 'A car stops at a red light.' }} onExit={cy.stub().as('onExit')} />,
      fakeApi());
  });

  // The fake visibilityState is an own property shadowing Document.prototype's getter; deleting it restores the real one.
  afterEach(() => cy.document().then((document) => Reflect.deleteProperty(document, 'visibilityState')));
});
