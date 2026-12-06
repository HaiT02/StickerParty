/// <reference types="vitest/config" />
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

const backend = process.env.STICKER_PARTY_API ?? 'http://localhost:5080';

// In development Vite serves the React app and forwards API, SignalR, sticker
// and avatar requests to the ASP.NET Core backend, so the browser sees a single origin.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': backend,
      '/stickers': backend,
      '/avatars': backend,
      '/health': backend,
      '/hubs': { target: backend, ws: true },
    },
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/test/setup.ts'],
    css: false,
  },
});
