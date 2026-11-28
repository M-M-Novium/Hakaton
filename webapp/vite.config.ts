/// <reference types="vitest/config" />
import { fileURLToPath, URL } from 'node:url'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig, loadEnv } from 'vite'

const defaultApiUrl = 'http://localhost:8080'

// The dev server forwards API, health and SignalR traffic to the .NET API so the
// browser sees a single origin (no CORS), exactly like nginx does in the container.
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')
  const apiUrl = env.VITE_API_PROXY_TARGET || defaultApiUrl

  return {
    plugins: [react(), tailwindcss()],
    resolve: {
      alias: {
        '@': fileURLToPath(new URL('./src', import.meta.url)),
      },
    },
    server: {
      host: true,
      proxy: {
        '/api': { target: apiUrl, changeOrigin: true },
        '/health': { target: apiUrl, changeOrigin: true },
        '/hubs': { target: apiUrl, changeOrigin: true, ws: true },
      },
    },
    test: {
      environment: 'jsdom',
      setupFiles: ['./src/test/setup.ts'],
    },
  }
})
