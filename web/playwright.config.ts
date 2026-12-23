import { defineConfig } from '@playwright/test'

// The checks run on their own database and ports, so they never touch a shop that is already running.
const database =
  process.env.ANYSHOP_E2E_DB ?? 'Host=localhost;Port=5432;Database=anyshop_e2e;Username=anyshop;Password=anyshop'
const api = 'http://localhost:5081'
const web = 'http://localhost:5174'

export default defineConfig({
  testDir: 'e2e',
  forbidOnly: !!process.env.CI,
  reporter: 'list',
  use: { baseURL: web, screenshot: 'only-on-failure', actionTimeout: 10_000 },
  webServer: [
    {
      command: `dotnet run --project ../src/API/AnyShop.Api -- --urls ${api}`,
      url: `${api}/api/auth/me`,
      timeout: 120_000,
      env: { ConnectionStrings__AnyShop: database },
    },
    { command: 'npx vite build && npx vite preview --port 5174', url: web, env: { ANYSHOP_API: api } },
  ],
})
