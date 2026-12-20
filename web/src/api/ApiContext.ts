import { createContext, use } from 'react';
import type { ApiClient } from './client.ts';

export const ApiContext = createContext<ApiClient | null>(null);

export function useApi()
{
  const api = use(ApiContext);

  if (api === null)
  {
    throw new Error('useApi was called outside an ApiContext provider.');
  }

  return api;
}
