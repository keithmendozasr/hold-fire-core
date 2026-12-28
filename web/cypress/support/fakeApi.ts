import type { Session } from '../../src/api/accounts.ts';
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

export const traineeSession = (overrides: Partial<Session> = {}): Session => ({
  accountId: 'account-1',
  name: 'Jo Trainee',
  email: 'jo@example.com',
  role: 'Trainee',
  mode: 'Trainee',
  canReadReasoning: false,
  ...overrides,
});

/** Every API call stubbed to succeed; a spec overrides what it checks. Call inside a test, since cy.stub needs one running. */
export function fakeApi(overrides: Partial<ApiClient> = {}): ApiClient
{
  return {
    getSession: cy.stub().as('getSession').resolves(traineeSession()),
    chooseMode: cy.stub().as('chooseMode').callsFake(async (mode: Session['mode']) => traineeSession({ role: 'Admin', mode })),
    signOut: cy.stub().as('signOut').resolves(),
    requestSignInLink: cy.stub().as('requestSignInLink').resolves(),
    signInWithLink: cy.stub().as('signInWithLink').resolves(traineeSession()),
    acceptInvitation: cy.stub().as('acceptInvitation').resolves(traineeSession()),
    signInWithPasskey: cy.stub().as('signInWithPasskey').resolves(traineeSession()),
    setUpPasskey: cy.stub().as('setUpPasskey').resolves(),
    getPasskeys: cy.stub().as('getPasskeys').resolves([]),
    addPasskey: cy.stub().as('addPasskey').resolves(),
    removePasskey: cy.stub().as('removePasskey').resolves(),
    getDeletionRequest: cy.stub().as('getDeletionRequest').resolves({ requestedAt: null }),
    requestDeletion: cy.stub().as('requestDeletion').resolves({ requestedAt: '2026-12-20T15:00:00Z' }),
    withdrawDeletion: cy.stub().as('withdrawDeletion').resolves({ requestedAt: null }),
    getLibrary: cy.stub().as('getLibrary').resolves({ currentCycle: null, replaysOpen: false, scenarios: [] }),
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
