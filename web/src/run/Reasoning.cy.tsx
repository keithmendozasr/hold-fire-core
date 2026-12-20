import Reasoning from './Reasoning.tsx';

describe('Reasoning', () =>
{
  beforeEach(() =>
  {
    cy.mount(<Reasoning decision="Shoot" onSubmit={cy.stub().as('onSubmit').resolves()} />);
  });
});
