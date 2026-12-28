import { fakeApi } from '../../cypress/support/fakeApi.ts';
import type { ApiClient } from '../api/client.ts';
import { ApiError } from '../api/http.ts';
import ImageView from './ImageView.tsx';

describe('ImageView', () =>
{
  let api: ApiClient;

  beforeEach(() =>
  {
    // Held open, so the only load event is the one a test fires.
    cy.intercept('GET', '/api/attempts/*/image*', { delay: 60_000, body: '' });

    api = fakeApi({ imageSrc: (imageUrl) => `/api${imageUrl}` });

    cy.mountWithApi(
      <ImageView
        attemptId="attempt-1"
        imageUrl="/attempts/attempt-1/image?t=token"
        displayTimeMs={1500}
        onHidden={cy.stub().as('onHidden')}
        onFailed={cy.stub().as('onFailed')} />,
      api);
  });

  it('shows the image and reports it rendered to the attempt API only once it loads', () =>
  {
    cy.get('img').should('not.be.visible');
    cy.get('@rendered').should('not.have.been.called');

    cy.get('img').trigger('load', { force: true });

    cy.get('img').should('be.visible');
    cy.get('@rendered').should('have.been.calledOnceWith', 'attempt-1');
  });

  it('ends the attempt with a plain message when the render report arrives too late', () =>
  {
    cy.get<sinon.SinonStub>('@rendered')
      .then((rendered) => rendered.rejects(new ApiError(409, { code: 'OutOfOrder' })));

    cy.get('img').trigger('load', { force: true });

    cy.get('@onFailed').should(
      'have.been.calledOnceWith',
      Cypress.sinon.match.has('message', 'The scene took too long to load on this connection, so this attempt has ended.'));
  });
});
