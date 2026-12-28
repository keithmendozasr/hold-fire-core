/** The admin that backend/tools/seed/seed.sql creates in a local stack. It exists nowhere else, so its key is no secret. */
const devAdmin = {
  accountId: '0b7c1d6e-0000-4000-8000-000000000402',
  credentialId: 'jn/E8luv2onOSmWRh2/kQaSJoLqkpyGZUUDv4V5LJwI=',
  privateKey: 'MIGHAgEAMBMGByqGSM49AgEGCCqGSM49AwEHBG0wawIBAQQgV/O+KvMuq0dRyATxXKjZWGdfRBz0rsIMjuLWjUFdugihRANCAATQNryVNu7kaMMDaLadGfTl3eLe5M/Z07+JT5Y0Y2/ULveE9KVNW1wrBz3sao6vXtVHTlJHx03grWRUEhC9eyfR',
};

const debug = <Result = unknown>(command: string, params: object = {}) =>
  Cypress.automation('remote:debugger:protocol', { command, params }) as Promise<Result>;

/** Gives the browser a device that holds the development admin's passkey and answers every prompt. */
export function holdDevAdminPasskey()
{
  cy.wrap(null, { log: false }).then(async () =>
  {
    await debug('WebAuthn.enable');

    const { authenticatorId } = await debug<{ authenticatorId: string }>('WebAuthn.addVirtualAuthenticator', {
      options: {
        protocol: 'ctap2',
        transport: 'internal',
        hasResidentKey: true,
        hasUserVerification: true,
        isUserVerified: true,
        automaticPresenceSimulation: true,
      },
    });

    await debug('WebAuthn.addCredential', {
      authenticatorId,
      credential: {
        credentialId: devAdmin.credentialId,
        privateKey: devAdmin.privateKey,
        isResidentCredential: true,
        rpId: 'localhost',
        userHandle: btoa(devAdmin.accountId),

        // The API refuses a count that does not rise, and the count it stored outlives this browser.
        signCount: Math.floor(Date.now() / 1000),
      },
    });
  });
}

export const dropPasskeys = () => cy.wrap(null, { log: false }).then(() => debug('WebAuthn.disable'));
