import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// /api へのリクエストは ASP.NET Core API に転送する。
// Docker Compose では API_URL=http://api:8080、ローカル実行では localhost:8080。
const apiUrl = process.env.API_URL ?? 'http://localhost:8080'

export default defineConfig({
  plugins: [react()],
  server: {
    host: true,
    port: 5173,
    proxy: {
      '/api': apiUrl,
    },
    // Windows / macOS の Docker でファイル変更が検知されないときは VITE_USE_POLLING=true にする
    watch: process.env.VITE_USE_POLLING === 'true' ? { usePolling: true } : undefined,
  },
})
