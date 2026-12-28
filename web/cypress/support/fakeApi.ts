import type { Session } from '../../src/api/accounts.ts';
import type { AdminAccount, PageOf } from '../../src/api/admin.ts';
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

export const adminAccount = (overrides: Partial<AdminAccount> = {}): AdminAccount => ({
  id: 'account-2',
  email: 'jo@example.com',
  name: 'Jo Trainee',
  role: 'Trainee',
  status: 'Active',
  isSetUp: true,
  canReadReasoning: false,
  createdAt: '2026-12-01T15:00:00Z',
  deletionRequestedAt: null,
  attemptCount: 0,
  ...overrides,
});

export const pageOf = <Item>(...items: Item[]): PageOf<Item> => ({ items, number: 1, size: 50, total: items.length });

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
    getAccounts: cy.stub().as('getAccounts').resolves(pageOf(adminAccount())),
    getDeletionRequests: cy.stub().as('getDeletionRequests').resolves(pageOf()),
    getAccount: cy.stub().as('getAccount').resolves(adminAccount()),
    createAccount: cy.stub().as('createAccount').resolves({ account: adminAccount(), emailSent: true }),
    resendInvitation: cy.stub().as('resendInvitation').resolves({ account: adminAccount(), emailSent: true }),
    sendPasskeySetupLink: cy.stub().as('sendPasskeySetupLink').resolves({ account: adminAccount(), emailSent: true }),
    disableAccount: cy.stub().as('disableAccount').resolves({ account: adminAccount(), emailSent: null }),
    enableAccount: cy.stub().as('enableAccount').resolves({ account: adminAccount(), emailSent: null }),
    changeRole: cy.stub().as('changeRole').resolves({ account: adminAccount(), emailSent: true }),
    setReasoningPermission: cy.stub().as('setReasoningPermission').resolves({ account: adminAccount(), emailSent: null }),
    deleteAccount: cy.stub().as('deleteAccount').resolves({ emailSent: true }),
    getAttempts: cy.stub().as('getAttempts').resolves(pageOf()),
    readAttemptText: cy.stub().as('readAttemptText').resolves({
      reasoning: 'His hands were empty.',
      noDecisionOtherText: null,
      feedback: null,
      questions: [],
      pointsCovered: [],
      pointsMissed: [],
    }),
    getAuditLog: cy.stub().as('getAuditLog').resolves(pageOf()),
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
