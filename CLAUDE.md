# Agent guide

AnyShop is a hobby project: a configurable .NET shop template.

- `docs/ROADMAP.md`: what to build now. Work on the first unfinished milestone only.
- `docs/BUSINESS_RULES.md`: how selling works. It wins over the other documents.
- `docs/ARCHITECTURE.md`, `docs/SECURITY.md`, `docs/CUSTOMIZATION.md`, `docs/OPERATIONS.md`: read when the work touches them.

These docs are a starting point, not a cage. Use your judgment for small choices and look for simpler ways. If a business rule seems wrong or impossible, explain the trade-off and ask the owner before changing it.

## Language

- Everything in the repository is in English: code, comments, file names, commits, pull requests, docs, logs and default UI text. The only exceptions are translations (`web/src/shared/i18n/*.json`) and what a country needs (forms in `*.books.json`, provinces and wards in `*.places.json`).
- Reply to the owner in casual Vietnamese, in plain words. Lead with the conclusion.

## Never break these

1. Stock movements, payments and refunds are never edited or deleted. Add a new record that reverses the old one.
2. A counter sale saves its order, payment and stock movements in one database transaction.
3. Order lines copy the name, SKU, price and cost at the time of sale.
4. Money and quantities are `decimal`, never floating point.
5. The server decides prices, totals and permissions. The only exception is a synced offline sale (rule 8.1).
6. Repeating a request never creates a second order, payment or refund.
7. Secrets are encrypted, never returned by the API, and never logged, committed or shown to an AI tool. The only exception is a new key for an AI assistant: the owner sees it once, when creating it, and only its hash is stored.

## Accounts

AI agents sign in only with the `ai.*` accounts. The developer's account belongs to the developer alone. Read `.claude/rules/ai-agent-accounts.md` before anything that needs a sign-in.

## Working style

- Follow the layers and patterns in `docs/ARCHITECTURE.md`. Put new code where the closest existing use case has it.
- Finish a thin slice from database to UI before widening it.
- Do not add microservices, Keycloak, a message broker or a free-form workflow engine without asking.
- Do not build features from later milestones early.
- Test business rules against real PostgreSQL, not the EF in-memory provider.
- Read the test database connection string from `ANYSHOP_TEST_DB`, so tests also work without Docker.
- Tick the roadmap items you completed in the same change.

## Commands

First-time setup is in `README.md`. PostgreSQL must be running.

| Task | Command |
|---|---|
| Database | `docker compose up -d --wait`, or a local PostgreSQL user `anyshop` that may create databases |
| Build | `dotnet build` |
| Server tests | `ANYSHOP_TEST_DB="Host=localhost;Username=anyshop;Password=anyshop;Database=postgres" dotnet test --no-build` |
| One test project | add `--project tests/AnyShop.ArchitectureTests` |
| One test class | add `--filter-class AnyShop.IntegrationTests.Orders.SaleTests` |
| Run the server | `dotnet run --project src/API/AnyShop.Api` (http://localhost:5080) |
| Run the web app | `npm run dev` in `web/` (http://localhost:5173) |
| Web checks | `npm run lint` and `npm run build` in `web/` |
| Browser checks | `npm run e2e` in `web/`; it starts its own server and database |
| Backup and restore | `ops/test-restore.sh <url>`; see `docs/OPERATIONS.md` |
| New migration | `dotnet tool restore`, then `dotnet ef migrations add <Name> --project src/API/AnyShop.Api -o Migrations` |

## Lessons

Add short, general lessons here when a mistake is likely to happen again. Remove lessons that are no longer true.

- A concurrency test proves nothing unless the requests overlap. Use `TestDatabase.OverlapAsync`, then remove the lock under test once and check that the test fails.
- Before comparing speed, check that the measured process is the new build: an old server that still holds the port answers instead.
- Links between tables of different modules, and triggers for append-only tables, are plain SQL in a migration. Add them there when you add a table.
- A translated text is only for the eye. Never use it as a key, in a comparison or in a request: `t()` gives another one in every language.
