import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { ApiContext } from './api/ApiContext.ts';
import { createApiClient } from './api/client.ts';
import App from './App.tsx';
import { takeLink } from './links.ts';
import './styles/tokens.css';
import './styles/app.css';

const link = takeLink();

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <ApiContext value={createApiClient()}>
      <App link={link} />
    </ApiContext>
  </StrictMode>,
);
