import type { ApiClient, AttemptResult } from '../../src/api/client.ts';

// Inline, because an image request answered by cy.intercept now and then fails, and the app reacts to a failed image.
const pixel = 'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==';

/** A graded right call; a spec overrides what it checks. */
export const attemptResult = (overrides: Partial<AttemptResult> = {}): AttemptResult => ({
  attemptId: 'attempt-1',
  gradingStatus: 'Graded',
  decision: 'NoShoot',
  score: 4,
  feedback: 'You read his empty hands.',
  questions: null,
  imageUrl: '/attempts/attempt-1/result/image',
  canRetryGrading: false,
  ...overrides,
});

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
    getResult: cy.stub().as('getResult').resolves(attemptResult()),
    retryGrading: cy.stub().as('retryGrading').resolves(attemptResult()),
    activity: cy.stub().as('activity').resolves(),
    left: cy.stub().as('left'),
    imageSrc: cy.stub().as('imageSrc').returns(pixel),
    ...overrides,
  };
}
