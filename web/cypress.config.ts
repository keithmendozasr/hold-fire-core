import { defineConfig } from 'cypress';

export default defineConfig({
  video: false,
  component: {
    devServer: {
      framework: 'react',
      bundler: 'vite',
    },
  },
  e2e: {
    baseUrl: process.env.HOLDFIRE_WEB ?? 'http://localhost:8081',
    supportFile: false,
    expose: {
      mail: process.env.HOLDFIRE_MAIL ?? 'http://localhost:8025',
    },
  },
});
