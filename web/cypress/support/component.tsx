import type { ReactNode } from 'react';
import { mount } from 'cypress/react';
import { ApiContext } from '../../src/api/ApiContext.ts';
import type { ApiClient } from '../../src/api/client.ts';
import '../../src/styles/tokens.css';
import '../../src/styles/app.css';

declare global
{
  namespace Cypress
  {
    interface Chainable
    {
      mount: typeof mount;
      mountWithApi(element: ReactNode, api: ApiClient): ReturnType<typeof mount>;
    }
  }
}

Cypress.Commands.add('mount', mount);

Cypress.Commands.add('mountWithApi', (element: ReactNode, api: ApiClient) => mount(<ApiContext value={api}>{element}</ApiContext>));
