import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

const apiTarget = process.env.HOLDFIRE_API ?? 'http://localhost:8080';

export default defineConfig({
  plugins: [react()],
  build: {
    target: 'es2026',
    // Lightning CSS takes browser targets, not an ECMAScript version; this is Vite's own baseline-widely-available list.
    cssTarget: ['chrome111', 'edge111', 'firefox114', 'safari16.4', 'ios16.4'],
  },
  server: {
    proxy: {
      // Same prefix-stripping proxy as web/nginx.conf, so the session cookie stays first-party (ADR 0003).
      '/api': {
        target: apiTarget,
        rewrite: (path) => path.replace(/^\/api/, ''),
      },
    },
  },
});
