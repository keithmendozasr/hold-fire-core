import { dropPasskeys, holdDevAdminPasskey } from '../support/devAdmin.ts';
import { lastLinkTo } from '../support/mail.ts';

// PRD 0002 T3, on to PRD 0004 T7 and PRD 0005's result screen with the stub grader. One test, since every run needs a trainee who has not trained yet.
describe('Main path', () =>
{
  afterEach(() =>
  {
    dropPasskeys();
  });

  it('enrolls a trainee, who signs in for the first time and runs a scenario to its result', () =>
  {
    const email = `trainee-${Date.now()}@example.com`;

    holdDevAdminPasskey();
    cy.visit('/');
    cy.contains('button', 'Sign in with a passkey').click();
    cy.contains('button', 'As an admin').click();
    cy.get('#new-email').type(email);
    cy.contains('button', 'Send the invitation').click();
    cy.contains('[role="status"]', 'We sent an invitation').should('be.visible');
    cy.contains('button', 'Sign out').click();
    cy.contains('h1', 'Sign in').should('be.visible');

    lastLinkTo(email).then((link) => cy.visit(link));
    cy.get('#name').type('Jo Trainee');
    cy.contains('button', 'Set up my account').click();
    cy.contains('button', 'Not now').click();

    cy.contains('button', 'Take the next scenario').click();

    cy.contains('h1', 'Before your first scenario').should('be.visible');
    cy.contains('button', 'I understand').click();

    cy.contains('h1', 'The situation').should('be.visible');
    cy.contains('button', 'Ready').click();

    cy.get<HTMLImageElement>('.image-overlay img')
      .should('be.visible')
      .and(($image) => expect($image[0].naturalWidth).to.be.greaterThan(0));
    cy.get('.image-overlay', { timeout: 30_000 }).should('not.exist');

    cy.contains('button', 'No Shoot').click();

    cy.contains('h1', 'Your reasoning').should('be.visible');
    cy.get('textarea').type('The driver kept both hands on the wheel and made no move toward me.');
    cy.contains('button', 'Submit').click();

    cy.contains('h1', 'Your result', { timeout: 30_000 }).should('be.visible');
    cy.get('.score').invoke('text').should('match', /^[0-5] out of 5$/);
    cy.get('.feedback').should('not.be.empty');
    cy.get<HTMLImageElement>('.result img')
      .should('be.visible')
      .and(($image) => expect($image[0].naturalWidth).to.be.greaterThan(0));
  });
});
