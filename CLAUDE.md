# Agent guide

AnyShop is a hobby project: a configurable .NET shop template. Read `docs/ROADMAP.md` first and work on the first unfinished milestone only. Read the other docs when the milestone touches them.

These docs are a starting point, not a cage. If you find a simpler or better approach, use your judgment for small choices. For a change to a core rule below, explain the trade-off and ask the owner first.

## Language

- Everything in the repository is in English: code, comments, file names, commits, pull requests, docs, logs and default UI text.
- Reply to the owner in casual Vietnamese, in plain words. Lead with the conclusion.

## Core rules

1. Stock changes only by adding rows to `stock_movements`. Never edit or delete a movement; add a reversing one.
2. An order, its stock movements and its cash payment commit in one database transaction.
3. Order lines copy the product name, SKU and price at the time of sale.
4. Every product has at least one variant. Orders and stock refer to variants, never to products.
5. Money is `decimal` with a currency code. Never use floating point.
6. The server calculates prices, totals and permissions. Never trust values sent by a client.
7. Commands that create orders or payments are idempotent: repeating the same request has no extra effect.
8. Secrets are encrypted at rest, write-only through the API, and never logged, committed or returned to an AI tool.
9. Configuration changes go through drafts once milestone 2 is complete. The UI and MCP must not have separate paths.

## Accounts

AI agents sign in only with the `ai.*` accounts. The developer's account belongs to the developer alone. Read `.claude/rules/ai-agent-accounts.md` before anything that needs a sign-in.

## Working style

- Finish a thin slice from database to UI before widening it.
- Do not add microservices, Keycloak, a message broker or a free-form workflow engine. Raise it with the owner if one seems necessary.
- Do not build features from later milestones early.
- Test the core rules against real PostgreSQL, including concurrent sales. Do not use the EF in-memory provider.
- Read the test database connection string from `ANYSHOP_TEST_DB` so tests work without Docker.
- Check current package documentation before using an API you are not sure about.
- Before saying work is done, build it, run the tests and exercise the changed flow. Report anything you could not check.
- Tick the roadmap items you completed in the same change.

## Commands

Add the exact build, test and run commands here as soon as milestone 1 creates them.

## Lessons

Add short, general lessons here when a mistake is likely to happen again. Remove lessons that are no longer true.
