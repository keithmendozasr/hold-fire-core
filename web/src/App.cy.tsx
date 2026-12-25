import { fakeApi } from '../cypress/support/fakeApi.ts';
import { serveImages } from '../cypress/support/serveImages.ts';
import App from './App.tsx';
import { readSubmittedAttempt, rememberSubmittedAttempt } from './result/submittedAttempt.ts';

describe('App', () =>
{
  const mount = (overrides: Parameters<typeof fakeApi>[0] = {}) => cy.mountWithApi(<App />, fakeApi(overrides));

  const expectRemembered = (attemptId: string | null) => cy.then(() => expect(readSubmittedAttempt()).to.equal(attemptId));

  beforeEach(() =>
  {
    localStorage.clear();
    serveImages();
  });

  it('comes back to the last submitted attempt, and forgets it once its result has been seen', () =>
  {
    rememberSubmittedAttempt('attempt-1');
    mount();

    cy.contains('.score', '4 out of 5').should('be.visible');
    expectRemembered('attempt-1');

    cy.contains('button', 'Back to the library').click();

    cy.contains('h1', 'Library').should('be.visible');
    expectRemembered(null);
  });
});
