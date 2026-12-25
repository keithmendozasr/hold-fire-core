import { fakeApi } from '../../cypress/support/fakeApi.ts';
import Run from './Run.tsx';

describe('Run', () =>
{
  const hidePage = () =>
    cy.document().then((document) =>
    {
      Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => 'hidden' });
      document.dispatchEvent(new Event('visibilitychange'));
    });

  const mount = (overrides: Parameters<typeof fakeApi>[0] = {}) =>
    cy.mountWithApi(
      <Run
        attempt={{ id: 'attempt-1', contextText: 'A car stops at a red light.' }}
        onSubmitted={cy.stub().as('onSubmitted')}
        onExit={cy.stub().as('onExit')} />,
      fakeApi(overrides));

  // The fake visibilityState is an own property shadowing Document.prototype's getter; deleting it restores the real one.
  afterEach(() => cy.document().then((document) => Reflect.deleteProperty(document, 'visibilityState')));

  it('reports the page as hidden to the attempt API', () =>
  {
    mount();

    cy.contains('button', 'Ready').should('be.visible');
    cy.get('@left').should('not.have.been.called');

    hidePage();

    cy.get('@left').should('have.been.calledOnceWith', 'attempt-1');
    cy.contains('This attempt has ended').should('be.visible');
  });

  it('reports the attempt as left once when a failure ends the run', () =>
  {
    mount({ ready: cy.stub().rejects(new Error('The server could not be reached.')) });

    cy.contains('button', 'Ready').click();

    cy.contains('This attempt has ended').should('be.visible');
    cy.get('@left').should('have.been.calledOnceWith', 'attempt-1');

    hidePage();

    cy.get('@left').should('have.been.calledOnce');
  });
});
