import type { ApiClient } from '../../src/api/client.ts';

/** Every API call stubbed to succeed; a spec overrides what it checks. Call inside a test, since cy.stub needs one running. */
export function fakeApi(overrides: Partial<ApiClient> = {}): ApiClient
{
  return {
    getLibrary: cy.stub().as('getLibrary').resolves({ currentCycle: null, replaysOpen: false, scenarios: [] }),
    devSignIn: cy.stub().as('devSignIn').resolves(),
    acknowledgeDisclaimer: cy.stub().as('acknowledgeDisclaimer').resolves(),
    startAttempt: cy.stub().as('startAttempt').resolves({ id: 'attempt-1', contextText: 'Context.' }),
    ready: cy.stub().as('ready').resolves({ imageUrl: '/attempts/attempt-1/image?t=token', displayTimeMs: 1500 }),
    rendered: cy.stub().as('rendered').resolves(),
    call: cy.stub().as('call').resolves(),
    submitNoDecision: cy.stub().as('submitNoDecision').resolves(),
    submitReasoning: cy.stub().as('submitReasoning').resolves(),
    activity: cy.stub().as('activity').resolves(),
    left: cy.stub().as('left'),
    imageSrc: (imageUrl: string) => `/api${imageUrl}`,
    ...overrides,
  };
}
