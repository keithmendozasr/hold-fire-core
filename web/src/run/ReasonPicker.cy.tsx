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
});
