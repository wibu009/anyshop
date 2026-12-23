# Agent guide

AnyShop is a hobby project: a configurable .NET shop template.

- `docs/ROADMAP.md`: what to build now. Work on the first unfinished milestone only.
- `docs/BUSINESS_RULES.md`: how selling works. It wins over the other documents.
- `docs/ARCHITECTURE.md`, `docs/SECURITY.md`, `docs/CUSTOMIZATION.md`: read when the work touches them.

These docs are a starting point, not a cage. Use your judgment for small choices and look for simpler ways. If a business rule seems wrong or impossible, explain the trade-off and ask the owner before changing it.

## Language

- Everything in the repository is in English: code, comments, file names, commits, pull requests, docs, logs and default UI text.
- Reply to the owner in casual Vietnamese, in plain words. Lead with the conclusion.

## Never break these

1. Stock movements, payments and refunds are never edited or deleted. Add a new record that reverses the old one.
2. A counter sale saves its order, payment and stock movements in one database transaction.
3. Order lines copy the name, SKU, price and cost at the time of sale.
4. Money and quantities are `decimal`, never floating point.
5. The server decides prices, totals and permissions. The only exception is a synced offline sale (rule 8.1).
6. Repeating a request never creates a second order, payment or refund.
7. Secrets are encrypted, never returned by the API, and never logged, committed or shown to an AI tool.

## Accounts

AI agents sign in only with the `ai.*` accounts. The developer's account belongs to the developer alone. Read `.claude/rules/ai-agent-accounts.md` before anything that needs a sign-in.

## Working style

- Finish a thin slice from database to UI before widening it.
- Do not add microservices, Keycloak, a message broker or a free-form workflow engine without asking.
- Do not build features from later milestones early.
- Test business rules against real PostgreSQL, not the EF in-memory provider.
- Read the test database connection string from `ANYSHOP_TEST_DB`, so tests also work without Docker.
- Tick the roadmap items you completed in the same change.

## Commands

Add the exact setup, build, test and run commands here as soon as milestone 1 creates them.

## Lessons

Add short, general lessons here when a mistake is likely to happen again. Remove lessons that are no longer true.
