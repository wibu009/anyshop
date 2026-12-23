# Roadmap

Work from top to bottom. A milestone is finished only when its acceptance check passes.

## Milestone 1: Sell one book

The goal is one thin, working path. It may look plain.

- [ ] Create the .NET 10 solution, PostgreSQL migrations and React app
- [ ] Add simple cookie sign-in with an owner account created from local settings on first run
- [ ] Seed a separate AI agent account and AI Sandbox location, for local development only (see `.claude/rules/ai-agent-accounts.md`)
- [ ] Create a `Quantity` product type with custom attributes
- [ ] Create a product with one variant, using a form generated from those attributes
- [ ] Receive stock at a default location
- [ ] Sell at the counter for cash
- [ ] Cancel the sale and return the stock
- [ ] Run build and tests in GitHub Actions with PostgreSQL
- [ ] Add setup, run and test commands to `README.md` and `CLAUDE.md`

**Acceptance check**

1. Create a "Book" type with an "Author" attribute, then add one book.
2. Receive 10 copies and sell 1. Stock shows 9.
3. Change the book's price. The old order keeps its old price.
4. Cancel the order. Stock shows 10, with every movement still in the ledger.
5. The developer and AI accounts can both sign in, the seeder leaves an existing developer account unchanged, and the application refuses to start with AI accounts enabled outside Development.
6. Automated tests prove that submitting the same order twice creates one order, and that two concurrent sales cannot both take the last copy.

## Milestone 2: Safe configuration

- [ ] Drafts, validation, preview, approval, publishing and rollback
- [ ] Move product types and feature toggles to this path
- [ ] Audit log
- [ ] MCP server that can create drafts but cannot publish them

**Acceptance check:** an AI assistant drafts a new product type through MCP, the owner previews and publishes it, and then rolls it back. An attempt to publish through MCP fails.

## Milestone 3: Three shops, one code base

- [ ] Variant generation from options such as size and color
- [ ] `Serial` tracking for phones
- [ ] Barcode search, shifts and receipts
- [ ] Returns
- [ ] Book, clothing and phone presets

**Acceptance check:** all three presets can receive, sell and return an item with no code changes between them.

## Milestone 4: Web shop

- [ ] Search, cart, guest checkout and order tracking
- [ ] Page builder and themes on the draft path
- [ ] Stock reservations that expire
- [ ] Cash on delivery and bank transfer QR

**Acceptance check:** the web shop and the counter sell from the same stock without overselling.

## Milestone 5: Payments and account protection

- [ ] Gateway contract, contract tests and one sandbox gateway
- [ ] Passkeys, delayed sensitive changes and owner notifications
- [ ] Staff limits and roles

**Acceptance check:** each stolen-account case in `SECURITY.md` has an automated test showing that the damage limit holds.

## Later

- Offline counter sales
- Remaining core features, then toggles and plugins from `FEATURES.md`
