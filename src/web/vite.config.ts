import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    // The website calls /api on its own address; in development that is passed on to the .NET API.
    proxy: { '/api': 'http://localhost:5080' },
  },
})
