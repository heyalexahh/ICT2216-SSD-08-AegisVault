import { defineConfig } from 'vitest/config'
import { loadEnv } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig(({ mode }) => {
  // a production bundle running on mock fixtures would be security theater - fail the build
  const env = loadEnv(mode, process.cwd(), '')
  if (mode === 'production' && env.VITE_USE_MOCK_API === 'true') {
    throw new Error('VITE_USE_MOCK_API must not be enabled in a production build.')
  }
  return ({
    plugins: [react()],
    define: mode === 'test' ? {
      'import.meta.env.VITE_USE_MOCK_API': JSON.stringify('true'),
    } : undefined,
    server: {
      proxy: {
        '/api': 'http://localhost:8080',
      },
    },
    // never ship source maps in the production bundle, so the minified JS can't be trivially
    // un-minified back to readable source (this is Vite's default; pinned here to keep it guaranteed)
    build: {
      sourcemap: false,
    },
    test: {
      environment: 'jsdom',
      setupFiles: './src/tests/setup.ts',
      globals: true,
    },
  })
})