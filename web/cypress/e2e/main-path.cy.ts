// PRD 0004 T7, the run's only end-to-end test. It stops at submit until PRD 0005's result screen is built, then goes on to it.
describe('Main path', () =>
{
  beforeEach(() =>
  {
    cy.request('POST', '/api/dev/sign-in', {});
  });

});
