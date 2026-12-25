# Customization

## One path for every change

```text
Create draft -> Validate -> Preview -> Human approval -> Publish -> Roll back if needed
```

The admin UI, industry presets and MCP tools use the same application commands and permission checks. A published version is never edited. Rolling back publishes an earlier version again, as a new version.

The shop has one chain of numbered versions. Each version holds the complete configuration; a draft holds only its changes: items to add, replace or remove. An item belongs to a section, such as `productTypes` or `features`, and has a key that never changes. The module that uses a section checks and applies it.

Configuration covers product types, attributes, options, extras such as toppings, feature toggles, settings, themes and pages. Orders, payments and stock are business records, so rolling back configuration never changes them. Validation rejects a rollback that would break existing records.

The preview is written by the module that applies the item, from the same reading of it. So a person never approves something that means something else to the server. An item that is almost right, such as a field with a wrong capital letter, is a problem and not a guess. The preview also warns about consequences that are easy to miss: using the key of an archived type or attribute brings it back together with its products.

Approval applies to one exact version of a draft. Editing it afterwards cancels the approval.

## Presets

A preset is a complete starting point for one kind of shop: product types with their attributes, options and the way stock is counted, and the settings that fit. The page "Quick start" puts one into a draft, and from there it takes the same path as every other change. Applying a second preset adds to the first; where both set the same thing, the later one wins, and the preview shows it.

There are presets for a book shop, a clothing shop, a phone shop and a café, each with a theme, a start page and a help page. They leave the tax rate at 0, because it depends on the country. To add one, add a file `<name>.preset.json` next to the others in the configuration module. A test publishes every listed preset and receives, sells and returns its products. What is made to order is only sold and returned.

A preset with `"kind": "Look"` only sets the theme, and one with `"kind": "Page"` only the start page. The designer offers 20 looks and 8 start pages, and every look goes with every page. They are made for very different customers and goods: toys, a pharmacy with older customers, jewellery, games, a café, cosmetics, furniture, handmade things, sports, the weeks before the Lunar New Year and more. Their texts are examples that the shop replaces. A test checks that all of them are valid and can be read.

## Three levels

1. **Settings:** attributes, toggles, limits and theme values. No code.
2. **Theme and pages:** about 55 theme values and pages of registered blocks, arranged in the designer and stored in the configuration.
3. **Plugins:** code for payment gateways, carriers, invoices and other integrations. Plugins declare their settings and permissions, and run outside the core process.

## Look and feel

The owner's requirements for the interface:

- **A new design of its own.** Do not reuse or adapt the interface of another project, including the owner's own Evently. Only its architecture was a model for AnyShop.
- **Very deep customization** for people who like to tinker. It goes far beyond a logo and a few colors: layout, components, type, spacing, motion and pages. Two shops should not look like the same template.
- **A quick start** for people who do not. They choose a kind of shop and get a complete setup: the usual selling processes, product types and a finished, good-looking interface. They can stop there, or change any part later.

Both ways write the same configuration through drafts, so a quick start is a starting point and never a separate mode. Deep customization stays inside the limits in [SECURITY.md](SECURITY.md): registered blocks and theme values, no raw scripts, and no custom code on checkout and sign-in pages.

### The designer

- **Right on the page:** the designer has the whole screen, and the preview is the real shop. Click a block to choose it, and click its words to change them there. The tools on the block move, copy and remove it, and the plus adds another one exactly there. The list on the left does the same with the mouse, a finger or the keyboard. If an AI or somebody else saves the draft meanwhile, your own work stays and you decide.
- **For people in a hurry:** choose a look and a start page. "All colors from this one" makes a whole palette from one color, and everything on it can be read. "Surprise me" mixes a look with new colors until something fits.
- **Theme:** colors, type, shapes, frames of pictures, patterns, spacing, motion, what falls from the sky in a season, the header, the footer, and the form of product lists and product pages. The draft warns about texts that are hard to read on their background.
- **Pages:** the start page and as many others as you like, from 22 blocks such as a welcome, products, a picture with points that lead to products, a countdown, a price list or a giant word. Every block can have its own background, lower edge, kind of title and way to appear, and can be only for phones or only for larger screens. The page with the key `home` is the start page. Every page can have a description and a picture for search engines and shared links. Products use their own.
- **Free canvas:** for people who like to play. Pictures, words, stickers and shapes lie anywhere and can be dragged in the preview. All sizes follow the width, so it looks the same on a phone.
- **For everybody who visits:** a look for older people has large letters and a button that makes them even larger. Motion never moves for people who asked their device for less. Letters on a color of your own become dark or light by themselves.
- **Events:** another look, start page and announcement with a first and a last moment, and lower prices if the shop wants. There are eleven ideas with their days, such as the Lunar New Year, the Mid-Autumn Festival or 11.11. The days of the lunar calendar are those of Vietnam. A person publishes an event once, months before if they like, and the shop changes and goes back by itself. An event lies over the normal look and changes nothing in it. Only one can happen at a time. The preview shows the event that somebody edits, whatever day it is. All moments are times of the shop.
- **Pictures:** JPEG, PNG, WebP and GIF. The browser makes them smaller before sending them, which also removes hidden data such as the place of a photo. SVG is refused, because it can contain code.
- **Videos** stay at YouTube or Vimeo. Their player loads only after a click, so nobody follows a visitor before that.

## Language and brightness

Everybody chooses the language and light or dark colors on their own device. A web shop first looks the way its owner designed it. If a visitor wants it dark (or light), all colors are made again from the accent. The switch "Visitors can switch between light and dark" in the designer turns this off, for example if your logo cannot be read on both.

What you write yourself, such as names of products and pages, stays in the language you wrote it in.

## Books for the accountant

The page "Books" has forms for several countries. "Change the form" makes a copy that belongs to the shop: titles, columns, rates and limits. For another country, start from "International". An AI assistant can write forms too, in the section `books`. Nobody verifies these forms, so an accountant has to check them.

## Rules for selling

On the page "Shop rules", a shop decides things that no setting covers, such as "three for two", a happy hour, a wholesale price from ten pieces on, at most two for each sale, or a check of the age. Each rule has a when, an if and a then. Start with a template, read the rule in words, and see what it would have done to the last 300 orders. Then it takes the path of every other change: draft, approval, publishing. An AI assistant can write rules too, in the section `rules`.

The admin area is not part of the configuration. It is neutral on purpose, because people look at it all day: black on white, with colors only for what is good, waits or is wrong. Every person can choose an accent color, the spacing and the size of the text on their own device, on the page "My account". Ctrl+K opens any page.

**Why not Puck:** the first plan was the page builder Puck. Its package brings a rich text editor, a simulated browser and a command line tool that is always the newest version. The forms already follow from the field definitions, so a small builder of our own needs none of that, and the server checks every value either way.

## Payment gateways

- **Known gateway:** choose it on the page "Payment gateways", enter its keys, make a test payment, then let customers use it. The security delay applies. VNPAY is the first one.
- **Unknown gateway:** write a class that implements `IPaymentGateway`: start a payment, check it, refund, check the refund, and read a signed message. Make a test class like `VnpayContractTests`, so the contract tests run against it, and register it in `PaymentsModule`. The page, the limits, the delays and the repeated tries then work without more code. Connectors that run as separate services come with the plugins.
- **Carriers:** GHN and GHTK are on the page "Carriers". Another one needs a class that implements `ICarrier`, and the same tests as they have.

## An AI that sees what it designs

Everything in the designer can also be done by an AI, in two ways. A person talks to an AI assistant that is connected through MCP, or writes a wish on the tab "Ask AI" and an AI worker does it. The worker is a script on a computer, or the server itself with the key of an AI provider. All of them change a draft and never the shop:

- **Small steps:** an edit has a path such as `blocks/2/title`, so nobody sends a whole page to change a title. A person who has the draft open sees each step within seconds and can undo it.
- **Seeing:** a link shows the draft for two hours without an account. It shows the normal look, or one event as if it were going on. `ops/look.mjs` takes pictures of it for an AI without a browser.
- **Pictures:** the AI lists those of the shop with their descriptions, and adds new ones from a public address or its own. Videos come from YouTube or Vimeo, by their address.

If a person and the AI change the draft at the same time, nobody loses work: the AI has to read the draft again. The person sees that there is a newer one and chooses, also if they left the page and come back later.

## MCP server

The MCP server lets an owner's AI assistant configure the shop. It is a thin adapter over the same commands as the UI.

| Allowed | Not allowed |
|---|---|
| Read the configuration schema and published configuration | Read secrets or customer personal data |
| Create and edit drafts | Approve or publish its own draft |
| Validate a draft and get a preview link | Change payout details, keys or security settings |
| Suggest product types, pages and toggles | Create payments or refunds |

The page "AI" lists all tools under "Connect an AI", straight from the server, with a guide for connecting. An AI reads how to work here when it connects (`AssistantTools.Instructions`). There is no tool to approve, publish or roll back, and the commands behind those refuse an AI as well.

The server is at `/api/mcp`. It is off until the owner turns on the feature "AI assistant". The owner creates a key for each assistant on the page "AI". The key opens only the MCP server, expires after at most 90 days, and can be revoked at once. An assistant can have at most 20 open drafts.

An AI assistant connects with its own identity and never signs in as the owner, so the audit log shows which changes came from AI. Its tokens are scoped, expire and can be revoked. Tool results mark customer-written text, such as reviews, as untrusted data, because it may contain instructions aimed at the AI. Human approval limits the damage if the AI follows them.
