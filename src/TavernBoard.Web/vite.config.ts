import react from '@vitejs/plugin-react';
import type { ProxyOptions } from 'vite';
import { defineConfig } from 'vitest/config';

const apiProxy: Record<string, ProxyOptions> = {
  '/api': {
    target: 'http://localhost:5000',
    changeOrigin: true,
    configure(proxy) {
      // Vite sends 500 when the API is down; 502 lets the client tell the two apart.
      proxy.on('error', (_error, _request, response) => {
        if ('writeHead' in response && !response.headersSent) {
          (response).writeHead(502, { 'Content-Type': 'text/plain' }).end();
        }
      });
    },
  },
};

export default defineConfig({
  plugins: [react()],
  build: { license: { fileName: 'licenses.md' } },
  server: { proxy: apiProxy },
  preview: { proxy: apiProxy },
  test: {
    environment: 'jsdom',
    environmentOptions: { jsdom: { url: 'http://localhost:3000' } },
    setupFiles: ['./src/test/setup.ts'],
    restoreMocks: true,
  },
});
