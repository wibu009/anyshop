# Architecture

## Shape

AnyShop is a modular monolith: one application and one PostgreSQL database, split into modules with clear boundaries. One deployment serves one shop, which may have several locations.

| Module | Responsibility |
|---|---|
| Catalog | Product types, attributes, products, variants |
| Inventory | Locations, receipts, movements, reservations, serial units |
| Orders | Carts, orders, handovers, returns |
| Payments | Payments, refunds, cash shifts, gateway connectors |
| Storefront | Pages, themes, public shop |
| Configuration | Drafts, versions, feature toggles, presets |
| Identity | Users, AI agents, roles, permissions, audit log |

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
  AnyShop.Modules.<Module>.Presentation/    One class per HTTP endpoint
tests/AnyShop.ArchitectureTests/      Layer and module rules
tests/AnyShop.IntegrationTests/       Business rules against PostgreSQL, one folder per module
web/src/features/<feature>/           React pages and types of one feature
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
- **Writes** go through entities and repositories. Entities have private setters and are created by factory methods that check the business rules. `IUnitOfWork` saves the changes.
- **Reads** are LINQ projections on `IReadDb`, which tracks nothing.
- **Expected refusals** are `Result` and `Error` values, not exceptions. An exception means a bug.
- **SQL** is written by hand only where LINQ has no equivalent: row locks (`RowLocks`), the lock on a request ID (`UnitOfWork`), the order number sequence, and migrations. The application layer cannot reach the raw SQL methods.
- **Packages** must be free to use commercially. The new versions of MediatR, MassTransit and AutoMapper are commercial products, so do not add them.

Modules call each other directly through contracts, because a counter sale must be saved in one transaction. Domain events and an outbox arrive with the first work that happens after the commit (milestone 6).

## Data model

The rules behind these tables are in [BUSINESS_RULES.md](BUSINESS_RULES.md). Tables marked M1 are needed for milestone 1. Add the others, and columns such as tax, discount, barcode, option values, archived status and reserved stock, when their milestone arrives.

| Table | Purpose | M1 |
|---|---|---|
| `product_types` | Name, tracking mode, attribute definitions (JSONB) | Yes |
| `products` | Type, name, attribute values (JSONB), status | Yes |
| `variants` | SKU, barcode, price, average cost, option values (JSONB) | Yes |
| `locations` | Shops and warehouses | Yes |
| `goods_receipts`, `goods_receipt_lines` | Goods received, with unit cost | Yes |
| `stock_movements` | Append-only ledger: variant, location, signed quantity, reason, source, actor | Yes |
| `stock_levels` | On-hand and reserved totals, updated with their sources | Yes |
| `stock_reservations` | Stock held for confirmed orders, with expiry | |
| `stock_units` | One row per serial-numbered item | |
| `orders` | ID, number, channel, location, status, totals, currency, actor | Yes |
| `order_lines` | Copied name, SKU, price, cost and quantity | Yes |
| `payments`, `refunds` | Method, amount, status, reference, actor | Yes |
| `returns`, `return_lines` | Returned quantity and condition, linked to order lines | Yes |
| `cash_shifts` | Opening float, expected and counted cash | |

The server validates attribute values against the product type. A test must be able to rebuild `stock_levels` from movements and active reservations.

## Consistency

- A counter sale saves its order, lines, payment and movements in one transaction.
- Every operation that changes stock first locks the rows of its variants, in ID order. This also protects the stock levels and the moving average cost. A row version on `stock_levels` makes the save fail if code ever forgets that lock.
- Database triggers reject updates and deletes on the ledger, payments, refunds and other finished documents.
- Calls to gateways, carriers and invoice providers happen after the transaction commits, through an outbox table: the request is saved with the business change, then sent and retried by a background worker.
- Every external call can be repeated safely.
