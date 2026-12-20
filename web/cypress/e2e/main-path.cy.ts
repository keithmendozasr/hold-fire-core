// PRD 0004 T7, the run's only end-to-end test. It stops at submit until PRD 0005's result screen is built, then goes on to it.
describe('Main path', () =>
{
  beforeEach(() =>
  {
    cy.request('POST', '/api/dev/sign-in', {});
  });

  it('runs a scenario from the disclaimer to submit', () =>
  {
    cy.visit('/');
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

    cy.contains('h1', 'Submitted').should('be.visible');
  });
});
