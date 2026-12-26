# Architecture

## Shape

AnyShop is a modular monolith: one application and one PostgreSQL database, split into modules with clear boundaries. One deployment serves one shop, which may have several locations.

| Module | Responsibility |
|---|---|
| Catalog | Product types, attributes, options, products, variants, categories, import and export |
| Inventory | Locations, suppliers, receipts, write-offs, counts, movements, reservations, serial units |
| Orders | Carts, orders, handovers, returns, exchanges, customers, their accounts and reviews, repairs |
| Payments | Payments, refunds, cash shifts, gateway connectors |
| Accounting | Books for the accountant, expenses, closed periods, electronic invoices |
| Storefront | Theme, pages, pictures, and what the web shop shows |
| Configuration | Drafts, versions, feature toggles, settings, presets |
| Identity | Users, passkeys, AI agents, roles, permissions, security settings, messages to the owner, audit log |

Each module owns its tables. Other modules use its public contracts, not its tables. Because it is one database, a use case may span modules in a single transaction. All modules share one `DbContext` and one connection. A module cannot reference another module's domain project, so the compiler keeps it out of the other module's tables.

## Layout

```text
src/API/AnyShop.Api/                  Host: configuration, migrations, error handling
src/Common/AnyShop.Common.*/          Shared building blocks, one project per layer
src/Modules/<Module>/
  AnyShop.Modules.<Module>.Domain/          Entities, business rules, errors, repository interfaces
  AnyShop.Modules.<Module>.Contracts/       What other modules may use
  AnyShop.Modules.<Module>.Application/     One folder per use case: command or query, validator, handler, response
  AnyShop.Modules.<Module>.Infrastructure/  Table mappings, repositories, module registration
  AnyShop.Modules.<Module>.Presentation/    HTTP endpoints
tests/AnyShop.ArchitectureTests/      Layer and module rules
tests/AnyShop.IntegrationTests/       Business rules against PostgreSQL, one folder per module
web/src/shop/                         The web shop for customers, at /
web/src/admin/                        The frame of the admin area and the counter, at /admin/
web/src/features/<feature>/           React pages and types of one feature of the admin area
tests/AnyShop.CarrierSimulator/       Plays the carriers GHN and GHTK, the marketplaces Shopee and TikTok Shop, the invoices of Viettel and a mail server, for development and tests
tests/AnyShop.VnpaySimulator/         Plays the payment gateway VNPAY, for development and tests
ops/                                  Backup, restore and other work on the server
web/src/shared/                       API client, hooks and UI used by several features
```

Create a module, or a layer of a module, when its milestone needs it, not in advance.

| Layer | May use |
|---|---|
| Domain | `Common.Domain` only. No framework |
| Contracts | `Common.Domain`, contracts of other modules |
| Application | Its own domain and contracts, `Common.Application`, contracts of other modules |
| Presentation | Its own application layer, `Common.Presentation` |
| Infrastructure | Everything in its module, `Common.Infrastructure` |

Project references enforce most of this, so code that breaks it does not compile. The architecture tests cover the rest.

## Patterns

- **CQRS without a library:** a use case is a command or a query with its own handler. Endpoints ask for `ICommandHandler` or `IQueryHandler` directly. `HandlerRegistration` wraps each handler in the behaviors it needs: logging, validation, and a transaction for an `ITransactionalCommand`. The wrapping is decided at startup, so there is no reflection per request.
- **Writes** go through entities and repositories. Entities have private setters and are created by factory methods that check the business rules. `IUnitOfWork` saves the changes. An `ISaveStep` adds what always follows from a change, such as a message to the customer, in the same transaction.
- **Reads** are LINQ projections on `IReadDb`, which tracks nothing.
- **Expected refusals** are `Result` and `Error` values, not exceptions. An exception means a bug.
- **Configuration sections:** a module that has something to configure implements `IConfigurationSection`: a schema, checks and applying. The configuration module owns drafts, approval, versions and rollback, and does not know what is inside a section.
- **Access:** every command and query carries an attribute that says who may use it: `Requires`, `OwnerOnly`, `SignedIn`, `Public` or `Job`, and `Confirmed` for sensitive ones. The check runs before the handler, no matter how the request arrives. Handlers ask `ICurrentAccess` for locations and limits. A test fails if an attribute is missing.
- **Selling without a connection:** `web/src/features/offline` calculates in the browser, because there is no server. It is the only copy of `SalePricing`, and both are tested with `tests/offline-prices.json`. `web/src/shared/lib/extras.ts` adds the prices of extras like `Extras.AddTo`. Change them together. `web/public/admin/sw.js` saves the application, never an answer of the API.
- **Work of AI workers** carries `Job`, and says with `ICounted` how many records it reads or changes. `JobBehavior` counts them with `IWorkMeter`, which locks a worker that goes over a limit. A new job needs an `AiJob`, an entry in `AiJobs`, its commands and queries, and endpoints below `/api/work` that start with instructions for the AI.
- **Sensitive changes** go through `SensitiveChanges`: request, tell the owner, wait, apply. A new kind needs a `ChangeKind` and a case in `ApplyAsync`.
- **AI providers** are a list in `AiProviders`: an address, a page for keys and some models. Claude goes through its SDK, all others through `ChatCompletionsClient`, which gives every answer back exactly as it came, because some providers refuse a conversation that lost their thoughts. A new provider is one line in that list. A local AI is the only one with an address in the network of the server, and it comes from the settings (`LocalAi`).
- **Messages** to the owner are saved with the change they are about, and a background worker sends them after the commit.
- **Outbox:** other work after the commit goes through `IOutbox`: a kind and an ID, saved in the same transaction. A background worker gives it to the `IOutboxHandler` of that kind, outside any transaction and at least once, until the handler says that it is finished. The details stay in the table of the module.
- **Payment gateways** implement `IPaymentGateway`, which only translates between AnyShop and one provider. `GatewayContractTests` say what every one of them must do. Calls to a gateway never run while a row is locked.
- **Secrets** are encrypted by `ISecretBox`. Its key comes from the configuration of the server and is not in the database.
- **Settings:** something that shops decide differently is a `YesNoSetting`, `NumberSetting`, `TextSetting` or `ChoiceSetting` that its module registers. It gets a default, checks, a preview, rollback and a field on the page "Shop settings" without more code. What must stay true when an order is old, such as the last day to return goods, is copied to the order. Rules about money and stock are not settings.
- **Rules of the shop** are the section `rules`. `RuleFile` reads one, `RuleText` says it in words, and `RuleBook` applies them; `SalePricing` takes the result before all other discounts. `web/src/features/offline/rules.ts` is the only copy of `RuleBook`, for tills without a connection, and both are tested with `tests/rules.json`. A new fact or action needs a line in each of them. Rules are a closed list on purpose: no formulas and no scripts, so every rule can be explained, tried and undone.
- **Carriers:** `ICarrier` translates between the shop and one company: places where it fetches goods, a quote, a booking, news, cancelling and the label. `DeliveryQuotes` asks for fees outside the transaction and writes them down, so saving an order never waits for a carrier. `CarrierBookingWorker` accompanies every parcel through the outbox, and a message of the carrier only wakes it up. A new carrier is a class next to `GhnCarrier`. The provinces and wards are in `vn.places.json`. They were compared between two independent lists in December 2026 and change by law about once in years.
- **Marketplaces:** `IMarketplace` only translates between a marketplace and the shop. `MarketplaceSync` in the outbox asks it every minute, outside of any transaction. For each shop one round is at work, because its tokens change, and it stops after two minutes, because other work waits. `MarketplaceOrders` writes down what it said about one order in one transaction. Nothing depends on a single round, because the next one asks again for everything that did not work.
- **Books:** every module that has something for the accountant implements `IBookSource` and gives its lines from its own ledgers. `BookKeeper` puts them into the form of a pack. The packs are the files `*.books.json` in the accounting module, and a shop can have its own in the section `books`, so a new country needs no code. A pack can only choose, group, add up and take a percentage. The sales report and the books count what came back with the same query, `ReturnedGoods`. `Workbook` writes the file for spreadsheets.
- **Languages:** the English text is the key. `t('Save {name}', { name })` in `web/src/shared/i18n` finds the translation in `vi.json`, and a text without one stays English. The server always writes English, because AIs read it and because many of its texts are kept for years, such as the audit log. `say()` translates them where people see them, with the patterns in `vi.server.json`. A name inside of a text stays as somebody typed it, unless the pattern says that this place has a text of AnyShop (`{=0}`). For another language, add two files and one name in `language.ts`; `npm run lint` lists what is missing, and also texts in the pages that nobody put into `t()`.
- **Theme and pages:** `ThemeDefinition` and `BlockDefinition` list every field once, with its kind, limits and default. The checks, the preview, the MCP schema and the forms of the designer all follow from that list. A new field needs one line there and the CSS or component that uses it.
- **Two web apps** come from one build, so a visitor does not download the admin area, and the admin area does not load what a shop designed. The designer shows the real web shop in a frame and sends it the unsaved design as a message.
- **Presets** are the files `*.preset.json` in the configuration module. A new one needs no code.
- **SQL** is written by hand only where LINQ has no equivalent: row locks (`RowLocks`), the lock on a request ID (`UnitOfWork`), the order number sequence, searching inside attribute JSON, and migrations. The application layer cannot reach the raw SQL methods.
- **Packages** must be free to use commercially. The new versions of MediatR, MassTransit and AutoMapper are commercial products, so do not add them.

Modules call each other directly through contracts, because a counter sale must be saved in one transaction. An order that nobody paid is found by a background worker, which checks it again under its lock.

## Several servers

The application keeps nothing in its memory that another request needs, so any number of servers can work side by side (`docs/OPERATIONS.md`, "Grow"). To keep it that way:

- What has to be remembered for minutes goes through `ITemporaryNotes`: questions for a passkey, and limits that count for the whole shop. It saves apart from the transaction of the request, with connections of its own (`SideConnections`): a request that waits for a second connection can stop a whole server.
- The keys for the session cookies are in `server_keys`, encrypted with `Secrets:Key`.
- Work in the background takes its next piece with a row lock and `SKIP LOCKED`, or checks everything again under a lock. It never relies on being alone.
- Rules that need order use locks of PostgreSQL, never a lock of C#.
- Migrations and first records run under one lock, so servers that start together do it once.

Only the limits for requests from one address count on each server. `SeveralServersTests` starts three servers on one database.

## Splitting a module later

AnyShop stays one application until there is a real reason to change that, such as one module needing its own release cycle or much more load than the rest. Until then, only the cheap preparation is done, and the architecture tests keep it in place:

- Modules know each other only through `Contracts`, which carry IDs and plain data. Nothing in them depends on running in the same process.
- A table belongs to one module, and no module reads another module's tables.
- Requests that change money or stock carry their own ID, so repeating them over an unreliable network is safe.

Moving a module out would still need this work, and none of it should be done in advance:

1. An implementation of its contract that calls the new service, and the module's own database.
2. A replacement for the shared transaction: an outbox and a compensating action for each step. Orders, inventory and payments share a transaction on every sale, so they would move last, or together.
3. Dropping the foreign keys that cross the new border. They are listed in the migrations.

## Data model

The rules behind these tables are in [BUSINESS_RULES.md](BUSINESS_RULES.md). Tables marked M1 are needed for milestone 1. Add the others, and columns such as reserved stock, when their milestone arrives.

| Table | Purpose | M1 |
|---|---|---|
| `table_codes` | What is printed on a table, and when it ended | M31 |
| `guest_requests` | What guests ask for with their phones, deleted after six hours | M31 |
| `point_moves` | An append-only ledger of the points of customers | M32 |
| `recipe_items` | What a variant or an extra is made of: ingredient and amount | M31 |
| `product_types` | Name, tracking mode, attribute definitions, extras with prices (JSONB) | Yes |
| `products` | Type, name, attribute values (JSONB), status | Yes |
| `categories` | Two levels of shelves for finding products | M24 |
| `product_imports` | Files that were imported, append-only | M24 |
| `variants` | SKU, barcode, price, average cost, option values (JSONB) | Yes |
| `locations` | Shops and warehouses, and one row for goods between two of them | Yes |
| `stock_transfers`, `stock_transfer_lines` | Goods sent from one location to another, and what arrived | M20 |
| `goods_receipts`, `goods_receipt_lines` | Goods received, with unit cost | Yes |
| `stock_movements` | Append-only ledger: variant, location, signed quantity, reason, source, actor | Yes |
| `stock_levels` | On-hand and reserved totals, updated with their sources | Yes |
| `stock_reservations` | Stock held for confirmed online orders, until they leave, are cancelled or expire | M5 |
| `stock_batches` | What is left of every batch at a location, with its expiry date. The ledger names the batch of every movement | M36 |
| `stock_units` | One row per serial-numbered item: status, cost, own price, the order that has it | M3 |
| `suppliers` | Name, phone, note | M3 |
| `stock_write_offs`, `stock_write_off_lines` | Damaged and lost goods | M3 |
| `stock_counts`, `stock_count_lines` | Expected, counted and corrected quantities, and the last movement before each product was counted. One open count per location | M3 |
| `orders` | ID, number, channel, location, status, totals, currency, actor, notes of the customer for its lines | Yes |
| `order_lines` | Copied name, options, extras, ingredients, SKU, serial number, price, discounts, tax, cost and quantity | Yes |
| `tabs` | What a table ordered and has not paid: location, name, when it opened and closed | M31 |
| `tab_rounds` | One time that a table ordered: number, time, actor, fingerprint | M31 |
| `made_tickets` | Which rounds and orders somebody made, when and who | M31 |
| `tab_removals` | What came off a tab unpaid: line, quantity, amount, actor | M31 |
| `repairs`, `repair_steps` | What customers brought: who, what, the fault, the status, the hash of the link, and every step with its actor | M38 |
| `repair_parts` | Goods that the shop used at its own cost, with their write-off | M38 |
| `special_prices` | Prices of a variant at a location, for a group or from a quantity on. The catalog has them | M39 |
| `customer_groups` | Name, and what the group pays less for everything | M39 |
| `shop_accounts`, `shop_account_sessions` | Customers who sign in to the web shop, their addresses, and the hashes of the secrets in their browsers | M40 |
| `shop_wishes` | Products that an account wants to remember | M40 |
| `product_reviews` | Stars and words of a customer about a product of an order, and who approved them | M40 |
| `delivery_settlement_refunds` | What a marketplace paid back to customers and took off from a payout | M41 |
| `marketplace_shops` | Shops at a marketplace, with the encrypted key of the app and the encrypted tokens | M41 |
| `marketplace_listings` | What is sold there, which variant it is, and the stock that the marketplace got last | M41 |
| `marketplace_orders` | Which order there became which order here, and what a person has to do | M41 |
| `tab_lines` | Copied name, extras, note and price, quantity, and how much came off or is paid | M31 |
| `order_rules` | What the shop's own rules did to an order, copied | M15 |
| `invoices`, `invoice_accounts` | Electronic invoices, which never change once they are issued, and the account at the provider with its encrypted password | M34 |
| `gift_cards`, `gift_card_moves` | The hash of the code, and an append-only ledger of the money on each card | M32 |
| `payments`, `refunds` | Method, amount, status, reference, actor | Yes |
| `returns`, `return_lines` | Returned quantity, condition and amount, linked to order lines | Yes |
| `order_contacts` | Name, phone and address of an online order, and the hash of its tracking link. Can be emptied | M5 |
| `shipments` | Who carries an order, and how it ended | M5 |
| `delivery_steps`, `carrier_links` | What happened on the way to the customer, and connected carriers with their encrypted keys | M21 |
| `carrier_bookings` | What the shop asked a carrier to fetch, the size and the cash of the parcel, and how far it is. One open booking for each order | M26 |
| `transfer_references` | What the bank wrote next to a transfer. Apart from the payment, so it can be removed | M5 |
| `refund_requests` | Refunds to a bank account, who asked and who decided | M5 |
| `delivery_settlements`, `delivery_settlement_payments` | Payouts of carriers and the payments they cover | M5 |
| `gateway_setups` | The account at a payment gateway, with encrypted secrets. New keys are a new row, because old payments need the old ones | M6 |
| `gateway_payments`, `gateway_refunds` | Every try to pay or pay back through a gateway. What is confirmed is also in `payments` and `refunds`, with the same ID | M6 |
| `offline_tills` | Browsers that may sell without a connection | M8 |
| `offline_sales` | What they sent, unchanged, with everything that did not fit and who looked at it | M8 |
| `ai_workers` | Job, responsible person, key hash, limits, and what it used in this hour and day | M7 |
| `design_wish_steps` | What an AI did for a wish, step by step | M14 |
| `designer_accounts` | AI employees: name, way of working, provider, model, limit and the encrypted key | M13 |
| `design_wishes` | What people ask the AI to change in a draft, and its answer | M12 |
| `reorder_suggestions` | What a worker suggests to order again, and who decided | M7 |
| `expenses` | What the shop paid for other things than goods, append-only | M16 |
| `customers`, `customer_payments` | People whom the shop knows, and what they paid for earlier sales (append-only). The debt itself is in `orders` | M23 |
| `money_moves` | Money between accounts and to suppliers, append-only. An entry that moves cash has a cash movement with the same ID | M22 |
| `supplier_returns`, `supplier_return_lines` | Goods that went back to a supplier, append-only | M22 |
| `closed_periods` | Days whose books somebody closed, with what they added up to | M16 |
| `temporary_notes` | What all servers have to remember for minutes | M17 |
| `server_keys` | Keys for the session cookies, encrypted | M17 |
| `customer_messages` | What the shop tells a customer about an order by email, and what became of it | M28 |
| `outbox_messages` | Work that happens after a transaction | M6 |
| `media_files`, `media_contents` | Pictures and their description. In the database, so one backup holds everything | M5 |
| `cash_shifts`, `cash_movements` | Opening float, expected and counted cash, and cash added or removed | M3 |
| `users`, `roles`, `passkeys` | Accounts, what they may do and where, and the public half of their passkeys | M4 |
| `authenticators`, `sessions` | Encrypted keys of authenticator apps with the hashes of recovery codes, and the browsers in which people are signed in | M30 |
| `shop_security`, `pending_changes`, `notifications` | Security settings, changes that wait, and messages to the owner | M4 |
| `configuration_versions` | Every published configuration, complete, append-only | M2 |
| `configuration_drafts` | Changes, revision, approval | M2 |
| `audit_entries` | Append-only log of sensitive actions | M2 |
| `audit_copy` | How far that log has reached the storage outside | M30 |
| `ai_assistants` | Name, responsible person, key hash, expiry | M2 |

The server validates attribute values against the product type. A test must be able to rebuild `stock_levels` from movements and active reservations.

## Consistency

- A counter sale saves its order, lines, payment and movements in one transaction.
- Every operation that changes stock first locks the rows of its variants, in ID order. This also protects the stock levels and the moving average cost. A row version on `stock_levels` and `stock_units` makes the save fail if code ever forgets that lock.
- Rows are locked in one order everywhere: the customer, their account in the web shop, the order, a repair, its tab, its variants, the code of a coupon, the books, the cash shift, the daily refund limit, the payments. Sales share the lock on the shift. Closing it, and taking cash out of it, waits for them.
- Database triggers reject updates and deletes on the ledger, payments, refunds and other finished documents.
- Calls to gateways, carriers and invoice providers happen after the transaction commits, through an outbox table: the request is saved with the business change, then sent and retried by a background worker. Every server has some lanes (`Outbox:Lanes`), which begin at once when a transaction with new work is committed, and otherwise look every 3 seconds. An `IOutboxGate` holds one kind of work back, for example while the mail server is away. On a small server with four cores, the queue itself does more than 1,000 pieces of work in a second, so the time that others need to answer is the limit: 8 lanes and 300 ms are about 27 in a second. Emails are the exception, with 3 at the same time for each server.
- Every external call can be repeated safely.
