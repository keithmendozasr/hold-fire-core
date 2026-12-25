import { createApiClient } from './client.ts';

describe('createApiClient', () =>
{
  const submits: [string, (api: ReturnType<typeof createApiClient>) => Promise<void>][] = [
    ['reasoning', (api) => api.submitReasoning('attempt-1', 'His hands were empty.')],
    ['no-decision', (api) => api.submitNoDecision('attempt-1', 'Pace', null)],
  ];

  for (const [route, submit] of submits)
  {
    it(`sends ${route} so that it outlives the page`, () =>
    {
      cy.stub(window, 'fetch').as('fetch').resolves(new Response(null, { status: 204 }));

      cy.then(() => submit(createApiClient()));

      cy.get('@fetch').should('have.been.calledOnceWith', `/api/attempts/attempt-1/${route}`, Cypress.sinon.match({ keepalive: true }));
    });
  }
});
