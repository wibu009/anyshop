import { defineConfig } from '@playwright/test'

// The checks run on their own database and ports, so they never touch a shop that is already running.
const database =
  process.env.ANYSHOP_E2E_DB ?? 'Host=localhost;Port=5432;Database=anyshop_e2e;Username=anyshop;Password=anyshop'
// The checks need a person who approves configurations. This owner exists only in the database of the checks.
export const owner = { email: 'e2e.owner@example.test', password: 'lamp-river-cousin-seven' }
const api = 'http://localhost:5081'
const web = 'http://localhost:5174'
/** Plays the carriers GHN and GHTK. */
export const carriers = 'http://localhost:5096'
/** Takes the messages of the shop and sends nothing on. `${carriers}/mails` has them. */
const mailPort = '5097'

export default defineConfig({
  testDir: 'e2e',
  // A shop has one chain of configuration versions, so tests that publish at the same time would disturb each other.
  workers: 1,
  forbidOnly: !!process.env.CI,
  reporter: 'list',
  use: { baseURL: web, screenshot: 'only-on-failure', actionTimeout: 10_000 },
  webServer: [
    {
      // The launch profile sets the simulator of somebody who develops, and only an argument is stronger.
      command: `dotnet run --project ../src/API/AnyShop.Api -- --urls ${api} --Carriers:Simulator ${carriers} --Invoices:Simulator ${carriers} --Marketplaces:Simulator ${carriers}`,
      url: `${api}/api/auth/me`,
      timeout: 120_000,
      env: {
        ConnectionStrings__AnyShop: database,
        Owner__Email: owner.email,
        Owner__Password: owner.password,
        Shop__WebUrl: web,
        Mail__Host: 'localhost',
        Mail__Port: mailPort,
        Mail__UseTls: 'false',
        Mail__From: 'shop@example.test',
        // One address signs in for everybody here, faster than people do. The server tests check the real limits.
        RateLimits__SignIn: '1000',
        RateLimits__Read: '5000',
      },
    },
    { command: `dotnet run --project ../tests/AnyShop.CarrierSimulator -- --urls ${carriers} --MailPort ${mailPort}`, url: carriers, timeout: 120_000 },
    { command: 'npx vite build && npx vite preview --port 5174', url: web, env: { ANYSHOP_API: api } },
  ],
})
