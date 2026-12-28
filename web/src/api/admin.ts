import * as z from 'zod';
import { accountRoleSchema, type AccountRole } from './accounts.ts';
import { requestParsed } from './http.ts';

const time = z.iso.datetime({ offset: true });

const page = <Item extends z.ZodType>(item: Item) => z.object({
  items: z.array(item),
  number: z.int().positive(),
  size: z.int().positive(),
  total: z.int().min(0),
});

export type PageOf<Item> = {
  items: Item[];
  number: number;
  size: number;
  total: number;
};

const accountSchema = z.object({
  id: z.guid(),
  email: z.string().nullable(),
  name: z.string().nullable(),
  role: accountRoleSchema,
  status: z.enum(['Active', 'Disabled']),
  isSetUp: z.boolean(),
  canReadReasoning: z.boolean(),
  createdAt: time,
  deletionRequestedAt: time.nullable(),
  attemptCount: z.int().min(0),
});

export type AdminAccount = z.infer<typeof accountSchema>;

const accountChangeSchema = z.object({
  account: accountSchema,

  /** Null when the change sends no email. False when it was made but its email could not be sent. */
  emailSent: z.boolean().nullable(),
});

export type AccountChange = z.infer<typeof accountChangeSchema>;

const attemptSchema = z.object({
  id: z.guid(),
  scenarioTitle: z.string(),
  kind: z.enum(['Scheduled', 'Replay']),
  state: z.string(),
  startedAt: time,
  decision: z.enum(['Shoot', 'NoShoot']).nullable(),
  noDecisionReason: z.enum(['SceneReading', 'CueInterpretation', 'Hesitation', 'FearOfError', 'Pace', 'Distraction', 'Other']).nullable(),
  gradingStatus: z.enum(['Pending', 'Graded', 'NotGraded', 'NotRequired']).nullable(),
  score: z.int().nullable(),
});

export type AdminAttempt = z.infer<typeof attemptSchema>;

const attemptTextSchema = z.object({
  reasoning: z.string().nullable(),
  noDecisionOtherText: z.string().nullable(),
  feedback: z.string().nullable(),
  questions: z.array(z.string()),
  pointsCovered: z.array(z.string()),
  pointsMissed: z.array(z.string()),
});

export type AttemptText = z.infer<typeof attemptTextSchema>;

const auditEntrySchema = z.object({
  id: z.guid(),
  at: time,
  actorAccountId: z.guid().nullable(),
  actorEmail: z.string().nullable(),

  /** Not an enum here: the log keeps old actions for good, and one this page does not know must not break it. */
  action: z.string(),
  targetKind: z.enum(['Account', 'Attempt']),
  targetId: z.guid(),
  role: accountRoleSchema.nullable(),
  reason: z.string().nullable(),
});

export type AuditEntry = z.infer<typeof auditEntrySchema>;

/** What to tell an admin for each reason the API gives for not changing an account. */
export const accountRefusals: Partial<Record<string, string>> = {
  NotAllowed: 'Only a super-admin can change an admin account.',
  OwnAccount: 'You cannot change your own account.',
  LastSuperAdmin: 'This is the last active super-admin, so the account must stay as it is.',
  EmailNotValid: 'That is not an email address.',
  EmailInUse: 'An account already has that email address.',
  AdminAddressRequired: 'An admin account needs an @holdfire.app email address.',
  NothingToChange: 'The account was already changed. Reload it to see how it is now.',
  AccountDisabled: 'Enable the account first.',
  AlreadySetUp: 'The user has already set up their account.',
  NotSetUp: 'The user has not set up their account. Send the invitation again instead.',
  NotAnAdmin: 'The account\'s role does not allow this.',
  TooManyLinks: 'This user was sent several links in the last hour. Try again later.',
  DeletionNotRequested: 'The user has withdrawn their request, so the account was not deleted.',
  DeletionPending: 'The user has asked for deletion. Carry it out, or have them withdraw it first.',
};

const changeAccount = (id: string, action: string, body?: object) =>
  requestParsed(accountChangeSchema, 'POST', `/admin/accounts/${id}/${action}`, { body });

export const adminCalls = {
  getAccounts: (search: string, number: number) =>
    requestParsed(page(accountSchema), 'GET', `/admin/accounts?${new URLSearchParams({ search, page: String(number) })}`),
  getDeletionRequests: (number: number) => requestParsed(page(accountSchema), 'GET', `/admin/deletion-requests?page=${number}`),
  getAccount: (id: string) => requestParsed(accountSchema, 'GET', `/admin/accounts/${id}`),
  createAccount: (email: string, role: AccountRole) =>
    requestParsed(accountChangeSchema, 'POST', '/admin/accounts', { body: { email, role } }),
  resendInvitation: (id: string) => changeAccount(id, 'invitation'),
  sendPasskeySetupLink: (id: string) => changeAccount(id, 'passkey-setup'),
  disableAccount: (id: string) => changeAccount(id, 'disable'),
  enableAccount: (id: string) => changeAccount(id, 'enable'),
  changeRole: (id: string, role: AccountRole) => changeAccount(id, 'role', { role }),
  setReasoningPermission: (id: string, granted: boolean) => changeAccount(id, 'reasoning-permission', { granted }),
  deleteAccount: (id: string) =>
    requestParsed(z.object({ emailSent: z.boolean().nullable() }), 'DELETE', `/admin/accounts/${id}`),
  getAttempts: (accountId: string, number: number) =>
    requestParsed(page(attemptSchema), 'GET', `/admin/accounts/${accountId}/attempts?page=${number}`),
  readAttemptText: (attemptId: string, reason: string) =>
    requestParsed(attemptTextSchema, 'POST', `/admin/attempts/${attemptId}/reasoning`, { body: { reason } }),
  getAuditLog: (number: number) => requestParsed(page(auditEntrySchema), 'GET', `/admin/audit-log?page=${number}`),
};
