import ReasonPicker from './ReasonPicker.tsx';

describe('ReasonPicker', () =>
{
  beforeEach(() =>
  {
    cy.mount(<ReasonPicker onSubmit={cy.stub().as('onSubmit').resolves()} />);
    cy.contains('label', 'Other').click();
  });
});
