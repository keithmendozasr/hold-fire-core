import ReasonPicker from './ReasonPicker.tsx';

describe('ReasonPicker', () =>
{
  beforeEach(() =>
  {
    cy.mount(<ReasonPicker onSubmit={cy.stub().as('onSubmit').resolves()} />);
    cy.contains('label', 'Other').click();
  });

  it('asks for the Other text and blocks submit while it is blank', () =>
  {
    cy.get('textarea').type('   ');

    cy.contains('Say why you didn\'t choose.').should('be.visible');
    cy.contains('button', 'Submit').should('be.disabled');
  });

  it('shows the length message and blocks submit past 200 characters', () =>
  {
    cy.get('textarea').invoke('val', 'a'.repeat(200)).type('{end}b');

    cy.contains('Keep it to 200 characters or fewer.').should('be.visible');
    cy.contains('button', 'Submit').should('be.disabled');

    cy.get('textarea').type('{backspace}');

    cy.contains('200 of 200 characters').should('be.visible');
    cy.contains('button', 'Submit').should('be.enabled');
  });
});
