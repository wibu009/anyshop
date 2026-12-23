# AnyShop

A configurable shop template built on .NET. Deploy it once, then set up any kind of shop from the UI: books, clothes, phones and more, sold online and at the counter from the same core.

> **Status:** planning. There is no runnable code yet. See the [roadmap](docs/ROADMAP.md).

## The idea

Most shop projects hard-code one kind of product. AnyShop keeps a small, strict core and makes everything around it configurable.

- **Hard core:** money, stock and orders are protected by code and cannot be configured into a broken state.
- **Soft shell:** product types, attributes, pages, themes and optional business features are data that the owner edits.
- **One path for every change:** the admin UI, industry presets and AI tools (through MCP) all create a draft, which is validated, previewed, approved by a person, published, and can be rolled back.
- **Assume accounts get stolen:** a compromised admin, staff or customer account should cause limited, recoverable damage.

## Planned stack

.NET 10, ASP.NET Core, EF Core, PostgreSQL, React, TypeScript, Vite, and [Puck](https://puckeditor.com) for visual page editing.

## Documentation

| Document | Contents |
|---|---|
| [Business rules](docs/BUSINESS_RULES.md) | How stock, orders, money and returns work |
| [Architecture](docs/ARCHITECTURE.md) | Modules, data model and consistency |
| [Security](docs/SECURITY.md) | Threat model and damage limits |
| [Customization](docs/CUSTOMIZATION.md) | Drafts, page builder, plugins and MCP |
| [Features](docs/FEATURES.md) | Full feature catalog, marked core, toggle or plugin |
| [Roadmap](docs/ROADMAP.md) | Milestones and acceptance checks |

Coding agents should start with [CLAUDE.md](CLAUDE.md).
