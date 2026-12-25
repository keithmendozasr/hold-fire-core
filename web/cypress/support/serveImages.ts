const pixel = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==';

// Copied, because a small Buffer's own `buffer` is a pool shared with other data.
const pixelBytes = () => new Uint8Array(Cypress.Buffer.from(pixel, 'base64')).buffer;

/** Answers the run's and the result's image links with a real image, for specs that need it to load. */
export const serveImages = () =>
  cy.intercept(/\/api\/attempts\/[^/]+\/(result\/)?image/, {
    headers: { 'Content-Type': 'image/png' },
    body: pixelBytes(),
  });
