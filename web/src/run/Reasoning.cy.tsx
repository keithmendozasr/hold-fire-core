import Reasoning from './Reasoning.tsx';

describe('Reasoning', () =>
{
  beforeEach(() =>
  {
    cy.mount(<Reasoning decision="Shoot" onSubmit={cy.stub().as('onSubmit').resolves()} />);
  });

  it('shows the minimum-length message and blocks submit under 20 characters', () =>
  {
    cy.get('textarea').type('Hands were visible');

    cy.contains('Write at least 20 characters. 18 so far.').should('be.visible');
    cy.contains('button', 'Submit').should('be.disabled');

    cy.get('textarea').type('.!');

    cy.contains('20 of 2,000 characters').should('be.visible');
    cy.contains('button', 'Submit').should('be.enabled');
  });

  it('shows the maximum-length message and blocks submit past 2,000 characters', () =>
  {
    cy.get('textarea').invoke('val', 'a'.repeat(2_000)).type('{end}b');

    cy.contains('Keep it to 2,000 characters or fewer. 2,001 now.').should('be.visible');
    cy.contains('button', 'Submit').should('be.disabled');

    cy.get('textarea').type('{backspace}');

    cy.contains('2,000 of 2,000 characters').should('be.visible');
    cy.contains('button', 'Submit').should('be.enabled');
  });
});
