# Customization

## One path for every change

```text
Create draft -> Validate -> Preview -> Human approval -> Publish -> Roll back if needed
```

The admin UI, industry presets and MCP tools use the same application commands and permission checks. A published version is never edited. Rolling back publishes an earlier version again, as a new version.

The shop has one chain of numbered versions. Each version holds the complete configuration; a draft holds only its changes: items to add, replace or remove. An item belongs to a section, such as `productTypes` or `features`, and has a key that never changes. The module that uses a section checks and applies it.

Configuration covers product types, attributes, options, feature toggles, settings, themes and pages. Orders, payments and stock are business records, so rolling back configuration never changes them. Validation rejects a rollback that would break existing records.

The preview is written by the module that applies the item, from the same reading of it. So a person never approves something that means something else to the server. An item that is almost right, such as a field with a wrong capital letter, is a problem and not a guess. The preview also warns about consequences that are easy to miss: using the key of an archived type or attribute brings it back together with its products.

Approval applies to one exact version of a draft. Editing it afterwards cancels the approval.

## Presets

A preset is a complete starting point for one kind of shop: product types with their attributes, options and the way stock is counted, and the settings that fit. The page "Quick start" puts one into a draft, and from there it takes the same path as every other change. Applying a second preset adds to the first; where both set the same thing, the later one wins, and the preview shows it.

There are presets for a book shop, a clothing shop and a phone shop. They leave the tax rate at 0, because it depends on the country. To add one, add a file `<name>.preset.json` next to the others in the configuration module. A test publishes every listed preset and receives, sells and returns its products.

## Three levels

1. **Settings:** attributes, toggles, limits and theme values. No code.
2. **Pages:** registered blocks arranged in Puck and stored as versioned JSON.
3. **Plugins:** code for payment gateways, carriers, invoices and other integrations. Plugins declare their settings and permissions, and run outside the core process.

## Look and feel

The current screens are plain on purpose. When the interface is designed, these are the owner's requirements:

- **A new design of its own.** Do not reuse or adapt the interface of another project, including the owner's own Evently. Only its architecture was a model for AnyShop.
- **Very deep customization** for people who like to tinker. It goes far beyond a logo and a few colors: layout, components, type, spacing, motion and pages. Two shops should not look like the same template.
- **A quick start** for people who do not. They choose a kind of shop and get a complete setup: the usual selling processes, product types and a finished, good-looking interface. They can stop there, or change any part later.

Both ways write the same configuration through drafts, so a quick start is a starting point and never a separate mode. Deep customization stays inside the limits in [SECURITY.md](SECURITY.md): registered blocks and theme values, no raw scripts, and no custom code on checkout and sign-in pages.

## Payment gateways

- **Known gateway:** choose it, enter its keys, run a test payment, then enable it. The security delay applies.
- **Unknown gateway:** build a connector that implements the AnyShop contract: create payment, check status, refund and verify notification. It must pass the contract tests before it can be enabled.

## MCP server

The MCP server lets an owner's AI assistant configure the shop. It is a thin adapter over the same commands as the UI.

| Allowed | Not allowed |
|---|---|
| Read the configuration schema and published configuration | Read secrets or customer personal data |
| Create and edit drafts | Approve or publish its own draft |
| Validate a draft and get a preview link | Change payout details, keys or security settings |
| Suggest product types, pages and toggles | Create payments or refunds |

Tools: `describe_shop`, `get_configuration_schema`, `create_draft`, `update_draft`, `validate_draft`, `preview_draft`. There is no tool to approve, publish or roll back, and the commands behind those refuse an AI as well.

The server is at `/api/mcp`. It is off until the owner turns on the feature "AI assistant". The owner creates a key for each assistant on the page "AI assistants". The key opens only the MCP server, expires after at most 90 days, and can be revoked at once. An assistant can have at most 20 open drafts.

An AI assistant connects with its own identity and never signs in as the owner, so the audit log shows which changes came from AI. Its tokens are scoped, expire and can be revoked. Tool results mark customer-written text, such as reviews, as untrusted data, because it may contain instructions aimed at the AI. Human approval limits the damage if the AI follows them.
