import { fakeApi } from '../../cypress/support/fakeApi.ts';
import { serveImages } from '../../cypress/support/serveImages.ts';
import { ApiError } from '../api/client.ts';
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

  const reasoning = 'His hands were empty and he stopped when I spoke.';

  const readyWithShortImage = () => cy.stub().resolves({ imageUrl: '/attempts/attempt-1/image?t=token', displayTimeMs: 50 });

  const mountToReasoning = (overrides: Parameters<typeof fakeApi>[0] = {}) =>
  {
    serveImages();
    mount({ ready: readyWithShortImage(), ...overrides });
    cy.contains('button', 'Ready').click();
    cy.contains('button', 'No Shoot').click();
    cy.get('textarea').type(reasoning);
  };

  it('waits for the grade and hands the attempt over once the submit answers', () =>
  {
    let answer: () => void = () => {};

    mountToReasoning({ submitReasoning: cy.stub().as('submit').returns(new Promise<void>((resolve) => { answer = resolve; })) });
    cy.contains('button', 'Submit').click();

    cy.get('@submit').should('have.been.calledOnceWith', 'attempt-1', reasoning);
    cy.contains('h1', 'Grading your answer').should('be.visible');
    cy.get('textarea').should('not.be.visible');
    cy.get('@onSubmitted').should('not.have.been.called');

    cy.then(() => answer());
    cy.get('@onSubmitted').should('have.been.calledOnceWith', 'attempt-1');
  });

  it('does not report leaving while the answer is graded', () =>
  {
    mountToReasoning({ submitReasoning: cy.stub().returns(new Promise(() => {})) });
    cy.contains('button', 'Submit').click();
    cy.contains('h1', 'Grading your answer').should('be.visible');

    hidePage();

    cy.contains('h1', 'Grading your answer').should('be.visible');
    cy.get('@left').should('not.have.been.called');
  });

  it('returns to the form with the text kept when the server refuses the reasoning', () =>
  {
    mountToReasoning({ submitReasoning: cy.stub().rejects(new ApiError(400, { title: 'The reasoning is too short.' })) });
    cy.contains('button', 'Submit').click();

    cy.contains('[role="alert"]', 'The reasoning is too short.').should('be.visible');
    cy.get('textarea').should('be.visible').and('have.value', reasoning);
    cy.contains('button', 'Submit').should('be.enabled');

    hidePage();

    cy.get('@left').should('have.been.calledOnceWith', 'attempt-1');
  });

  it('hands the attempt over when the answer to the submit is lost', () =>
  {
    mountToReasoning({ submitReasoning: cy.stub().rejects(new TypeError('Failed to fetch')) });
    cy.contains('button', 'Submit').click();

    cy.get('@onSubmitted').should('have.been.calledOnceWith', 'attempt-1');
    cy.get('@left').should('not.have.been.called');
  });

  it('ends the run when the server had already ended the attempt', () =>
  {
    mountToReasoning({ submitReasoning: cy.stub().rejects(new ApiError(409, { title: 'The attempt has ended.', code: 'AttemptEnded' })) });
    cy.contains('button', 'Submit').click();

    cy.contains('h1', 'This attempt has ended').should('be.visible');
    cy.get('@onSubmitted').should('not.have.been.called');
    cy.get('@left').should('not.have.been.called');
  });

  it('submits a no decision the same way', () =>
  {
    serveImages();
    mount({ ready: readyWithShortImage(), submitNoDecision: cy.stub().as('submit').rejects(new ApiError(504, null)) });
    cy.contains('button', 'Ready').click();
    cy.contains('label', 'I was afraid of making the wrong call.', { timeout: 10_000 }).click();
    cy.contains('button', 'Submit').click();

    cy.get('@submit').should('have.been.calledOnceWith', 'attempt-1', 'FearOfError', null);
    cy.get('@onSubmitted').should('have.been.calledOnceWith', 'attempt-1');
  });
});
