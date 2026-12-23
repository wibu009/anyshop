import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

const proxy = { '/api': process.env.ANYSHOP_API ?? 'http://localhost:5080' }

export default defineConfig({
  plugins: [react()],
  // Two applications: the web shop for customers at /, and the one for people who work in the shop at /admin/.
  build: { rolldownOptions: { input: ['index.html', 'admin/index.html'] } },
  server: { port: 5173, strictPort: true, proxy },
  preview: { strictPort: true, proxy },
})
