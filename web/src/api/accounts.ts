import * as z from 'zod';
import { createPasskey, getPasskey } from '../passkeys.ts';
import { request, requestParsed } from './http.ts';

export const accountRoleSchema = z.enum(['Trainee', 'Admin', 'SuperAdmin']);

export type AccountRole = z.infer<typeof accountRoleSchema>;

const sessionSchema = z.object({
  accountId: z.guid(),
  name: z.string().nullable(),
  email: z.string().nullable(),
  role: accountRoleSchema,

  /** Null until an admin has chosen how to continue. */
  mode: z.enum(['Trainee', 'Admin']).nullable(),
  canReadReasoning: z.boolean(),
});

export type Session = z.infer<typeof sessionSchema>;

export type SessionMode = NonNullable<Session['mode']>;

const promptSchema = z.object({
  challengeId: z.guid(),
  options: z.looseObject({}),
});

const passkeySchema = z.object({
  id: z.guid(),
  createdAt: z.iso.datetime({ offset: true }),
  lastUsedAt: z.iso.datetime({ offset: true }).nullable(),
});

export type Passkey = z.infer<typeof passkeySchema>;

const deletionRequestSchema = z.object({
  requestedAt: z.iso.datetime({ offset: true }).nullable(),
});

export type DeletionRequest = z.infer<typeof deletionRequestSchema>;

/** Each passkey call asks the API for options, has the browser answer them, and sends the answer back. */
async function answerPrompt(path: string, body: object | undefined, answer: (options: object) => Promise<unknown>)
{
  const prompt = await requestParsed(promptSchema, 'POST', `${path}/options`, { body });

  return { challengeId: prompt.challengeId, credential: await answer(prompt.options) };
}

export const accountCalls = {
  getSession: () => requestParsed(sessionSchema, 'GET', '/session'),
  chooseMode: (mode: SessionMode) => requestParsed(sessionSchema, 'POST', '/session/mode', { body: { mode } }),
  signOut: () => request('POST', '/session/sign-out'),
  requestSignInLink: (email: string) => request('POST', '/sign-in/links', { body: { email } }),
  signInWithLink: (token: string) => requestParsed(sessionSchema, 'POST', '/sign-in/link', { body: { token } }),
  acceptInvitation: (token: string, name: string) =>
    requestParsed(sessionSchema, 'POST', '/invitations/accept', { body: { token, name } }),
  signInWithPasskey: async () =>
    requestParsed(sessionSchema, 'POST', '/sign-in/passkey', { body: await answerPrompt('/sign-in/passkey', undefined, getPasskey) }),
  setUpPasskey: async (token: string, name: string | null) =>
    request('POST', '/passkey-setup', { body: { token, name, ...await answerPrompt('/passkey-setup', { token }, createPasskey) } }),
  getPasskeys: () => requestParsed(z.array(passkeySchema), 'GET', '/me/passkeys'),
  addPasskey: async () => request('POST', '/me/passkeys', { body: await answerPrompt('/me/passkeys', undefined, createPasskey) }),
  removePasskey: (id: string) => request('DELETE', `/me/passkeys/${id}`),
  getDeletionRequest: () => requestParsed(deletionRequestSchema, 'GET', '/me/deletion-request'),
  requestDeletion: () => requestParsed(deletionRequestSchema, 'POST', '/me/deletion-request'),
  withdrawDeletion: () => requestParsed(deletionRequestSchema, 'DELETE', '/me/deletion-request'),
};
