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

Each module owns its tables. Other modules use its public contracts, not its tables. Because it is one database, a use case may span modules in a single transaction. All modules share one `DbContext` and one connection, but their entity classes are `internal`, so the compiler keeps other modules out of their tables.

Suggested layout:

```text
src/AnyShop.Api/            Host and HTTP endpoints
src/AnyShop.Modules.*/      Business modules
src/AnyShop.Shared/         Small shared building blocks
web/                        React admin, POS and storefront
tests/                      Unit and integration tests
```

Create a module when its milestone needs it, not in advance.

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
- Every operation that changes stock first locks the rows of its variants, in ID order. This also protects the moving average cost. Taking stock then uses a conditional update.
- Database triggers reject updates and deletes on the ledger, payments, refunds and other finished documents.
- Calls to gateways, carriers and invoice providers happen after the transaction commits, through an outbox table: the request is saved with the business change, then sent and retried by a background worker.
- Every external call can be repeated safely.
