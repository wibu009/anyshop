# Architecture

## Shape

AnyShop is a modular monolith: one application and one PostgreSQL database, split into modules with clear boundaries. One deployment serves one shop, which may have several locations.

| Module | Responsibility |
|---|---|
| Catalog | Product types, attributes, products, variants |
| Inventory | Locations, stock movements, serial-numbered units |
| Orders | Carts, orders, cancellations, returns |
| Payments | Payments, refunds, gateway connectors |
| Storefront | Pages, themes, public shop |
| Configuration | Drafts, versions, feature toggles, presets |
| Identity | Users, roles, permissions, audit log |

Each module owns its tables. Other modules use its public contracts, not its tables. Because it is one database, a use case may span modules in a single transaction.

Suggested layout:

```text
src/AnyShop.Api/            Host and HTTP endpoints
src/AnyShop.Modules.*/      Business modules
src/AnyShop.Shared/         Small shared building blocks
web/                        React admin, POS and storefront
tests/                      Unit and integration tests
```

## Stock tracking

Shops differ mainly in how they count stock, not in their attributes.

| Mode | Example | When |
|---|---|---|
| `Quantity` | Books, clothes by size and color | Milestone 1 |
| `Serial` | Phones with an IMEI | Milestone 3 |
| `Batch` | Food with expiry dates | Later |
| `Unique` | Vehicles | Later |

Size and color are variants. They do not need their own tracking mode. A product type's mode cannot change after its products have stock movements.

## Core data model

| Table | Purpose |
|---|---|
| `product_types` | Name, tracking mode, attribute definitions (JSONB) |
| `products` | Type, name, attribute values (JSONB), status |
| `variants` | SKU, barcode, price, option values (JSONB) |
| `locations` | Shops and warehouses |
| `stock_units` | One row per serial-numbered item, with its status |
| `stock_movements` | Append-only ledger: variant, location, signed quantity, reason, reference |
| `stock_levels` | On-hand and reserved totals, updated with the ledger |
| `orders` | Client-generated ID, channel, status, totals, currency |
| `order_lines` | Variant plus copied name, SKU, price and quantity |
| `payments` | Method, amount, status, gateway reference |

The server validates attribute values against the product type's definitions. `stock_levels` must always equal the sum of its movements, and a test must be able to rebuild it from the ledger.

## Orders

Every channel uses the same order engine. A channel only changes how an order is collected.

```text
Draft -> Confirmed -> Fulfilled -> Completed
            |             |
            v             v
        Cancelled      Returned
```

An in-store sale can move from `Draft` to `Completed` in one transaction. Optional features add steps at defined points. They cannot remove core checks.

To prevent overselling, a sale updates the stock level with a conditional update or row lock. It fails if there is not enough stock.

## Offline sales

This comes in a later milestone, but the core must allow it from the start.

- The POS creates the order ID and stores the order locally until it is sent.
- Sending the same order twice records it once.
- An offline sale has already left the shop, so it is accepted even if stock becomes negative. The conflict is flagged for the owner, and online orders that can no longer be filled wait for review.
