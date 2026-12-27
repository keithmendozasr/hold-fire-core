// PRD 0004 T7, the run's only end-to-end test, on to PRD 0005's result screen with the stub grader.
describe('Main path', () =>
{
  beforeEach(() =>
  {
    cy.request('POST', '/api/dev/sign-in', {});
  });

  it('runs a scenario from the disclaimer to the result', () =>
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

    cy.contains('h1', 'Your result', { timeout: 30_000 }).should('be.visible');
    cy.get('.score').invoke('text').should('match', /^[0-5] out of 5$/);
    cy.get('.feedback').should('not.be.empty');
    cy.get<HTMLImageElement>('.result img')
      .should('be.visible')
      .and(($image) => expect($image[0].naturalWidth).to.be.greaterThan(0));
  });
});
