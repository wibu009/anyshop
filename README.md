# AnyShop

A configurable shop template built on .NET. Deploy it once, then set up any kind of shop from the UI: books, clothes, phones and more, sold online and at the counter from the same core.

> **Status:** milestones 1 to 31 of the [roadmap](docs/ROADMAP.md) work: set up a book, clothing or phone shop or a café from a preset, receive goods, sell them with discounts and tax, print a receipt, take goods back or exchange them, count the stock and close the cash register. Every change of the configuration goes through a draft, an approval and a version that can be rolled back, with help from an AI assistant if you want. Staff have roles, locations and limits, people sign in with passkeys, and sensitive changes wait 24 hours. Customers can order in a web shop that you design yourself, and it shares its stock with the counter. It changes its look and prices for events by itself, and an AI can design it with you. Customers pay on delivery, by bank transfer or through VNPAY. GHN and GHTK say their fee and day while a customer orders, come with one click, and report where the parcel is. Known customers can pay later, the shop sees what it owes its suppliers, and products come from a spreadsheet and get labels with barcodes. Nobody has reviewed the security from outside, and the connections to VNPAY, GHN and GHTK were only tested against simulators, so do not run a real shop with it.

## The idea

Most shop projects hard-code one kind of product. AnyShop keeps a small, strict core and makes everything around it configurable.

- **Hard core:** money, stock and orders are protected by code and cannot be configured into a broken state.
- **Soft shell:** product types, attributes, pages, themes and optional business features are data that the owner edits.
- **One path for every change:** the admin UI, industry presets and AI tools (through MCP) all create a draft, which is validated, previewed, approved by a person, published, and can be rolled back.
- **Assume accounts get stolen:** a compromised admin, staff or customer account should cause limited, recoverable damage.

## Stack

.NET 10, ASP.NET Core, EF Core, PostgreSQL, React, TypeScript and Vite.

## Run it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js 22](https://nodejs.org) or later, and PostgreSQL 16 or later.

1. Start the database: `docker compose up -d --wait`. Without Docker, create a PostgreSQL user `anyshop` with password `anyshop` that may create databases, for example `CREATE ROLE anyshop LOGIN CREATEDB PASSWORD 'anyshop';`. To use another database, set `ConnectionStrings__AnyShop`.
2. Choose the password of your own account, `dev@anyshop.local`. It needs at least 10 characters and stays on your computer:

   ```bash
   dotnet user-secrets set "Owner:Password" "<your password>" --project src/API/AnyShop.Api
   ```

3. Start the server. It creates the tables, your account, the AI agent account and two locations on the first run:

   ```bash
   dotnet run --project src/API/AnyShop.Api
   ```

4. In a second terminal, start the web app. The admin area is at http://localhost:5173/admin/, and the web shop at http://localhost:5173. While the web shop is closed, only people who are signed in see it:

   ```bash
   cd web
   npm ci
   npm run dev
   ```

The owner account is created only while no owner exists. Changing the setting later does not change its password. AI agents use their own account; see [the rules](.claude/rules/ai-agent-accounts.md).

## First steps in the shop

1. **Quick start:** choose the kind of shop, look at the draft, approve and publish it.
2. **New product**, then **Receive goods**. If you have many products already, **Import and export** reads them from a spreadsheet and shows everything before it saves anything. **Labels** prints barcodes for products that have none.
3. **Cash shifts:** open a shift with the cash that is in the drawer. Without one, nothing can be sold for cash.
4. **Sell:** scan or choose products. Returns and exchanges are on the page of the order.
5. **Shop settings:** the name on the receipt, tax, discounts, days to return goods and how amounts are written.
6. **Locations** (under "Set up"): add your other shops and storerooms. **Move goods** sends stock from one to another.

The currency is set once, before the first order, with `Shop__Currency` (`VND` by default).

## Open the web shop

1. **Quick start** has already prepared a look, a start page and a help page. **Design** changes them: choose one of 20 looks and a ready page, click the words on the page and write your own, and add, move or remove blocks right there. The preview is the real shop.
2. On the page of a product, add pictures and a description, and turn on "Show it in the web shop".
3. **Shop settings**, group "Web shop": delivery, pick up, fees, and how customers may pay.
4. For bank transfers, enter your account on the page **Security**. With the VietQR code of the bank, customers get a QR code, in the web shop and at the counter. A person confirms every transfer. At the counter, that needs the permission "Take bank transfers".
5. **Web shop:** open it, and choose the location whose stock it sells.
6. To take cards and banking apps, open **Payment gateways**, enter the keys of your VNPAY account, make a test payment and turn it on. The server needs a key for secrets first; see [docs/OPERATIONS.md](docs/OPERATIONS.md).
7. **Online orders** shows what to do next: send, hand over, report a delivery, refund. **Money from carriers** lists what they collected and still owe you.
8. Customers see when an order arrives and every step on the way. If somebody of the shop brings it, give them the permission "Bring orders to customers". They open **My deliveries** on their phone, and the customer sees them on a map.

Coming from an earlier version: roles that exist already do not get the new permissions. Add them on the page "Roles": work on online orders, see contacts, confirm payments, approve refunds, pay suppliers, change customers, let customers pay later.

### On a server

`npm run build` in `web/` creates static files. `ops/Caddyfile` is a ready web server for them, with HTTPS and the headers that protect the pages: see [docs/OPERATIONS.md](docs/OPERATIONS.md#the-web-server). With another one, serve them and `/api` from one address, with `admin/index.html` for `/admin/`, and `index.html` for every unknown path except below `/assets/`. When you update, copy `assets/` first and the pages last, so no page names a file that is not there yet. Set `Shop__WebUrl` to that address and `Shop__TrustedProxies__0` to the address of the reverse proxy, or all visitors share one limit. `RateLimits__Read`, `RateLimits__Picture`, `RateLimits__Order`, `RateLimits__Guess` and `RateLimits__SignIn` change how many requests one address may send in a minute.

### Try paying online without an account

A simulator plays VNPAY on your computer. Start it in another terminal:

```bash
dotnet run --project tests/AnyShop.VnpaySimulator --urls http://localhost:5090
```

Then choose "Practice" on the page **Payment gateways**. The merchant code and the secret are the constants in `tests/AnyShop.VnpaySimulator/Simulator.cs`. Its page can also cancel, pay too little or too much, and lose the message to the shop. For the test system of VNPAY, register there and choose "Test system of the gateway". VNPAY cannot reach `localhost`, so the shop finds out about a payment when the customer comes back, or a few minutes later.

### Send with a carrier

To send with GHN or GHTK, open **Carriers** and follow [docs/OPERATIONS.md](docs/OPERATIONS.md). A simulator plays both on your computer:

```bash
dotnet run --project tests/AnyShop.CarrierSimulator --urls http://localhost:5095
```

Then choose "Practice" on the page **Carriers**. The token is `practice-token`. On http://localhost:5095 you play the driver: pick a parcel up, bring it, fail, or lose it.

### Sell at a marketplace

The same simulator plays Shopee and TikTok Shop. On the page **Marketplaces**, choose "Practice" and enter the numbers and keys from http://localhost:5095/markets. There you offer something, buy it, and send, finish or cancel the order.

### Send emails

The same simulator is a mail server that sends nothing on. With it you can try the messages to customers and their accounts in the web shop. Start it with one more argument, and the shop with these settings:

```bash
dotnet run --project tests/AnyShop.CarrierSimulator --urls http://localhost:5095 --MailPort 5097
```

```bash
Mail__Host=localhost Mail__Port=5097 Mail__UseTls=false Mail__From=shop@example.test dotnet run --project src/API/AnyShop.Api
```

http://localhost:5095/mailbox shows every message.

### Write electronic invoices

The same simulator plays the invoices of Viettel. On the page **Invoices**, choose "Practice" and sign in as `0100109106-215` with `practice-password`. A company with the tax code `9999999999` is refused.

## Accounts and security

- **My account:** add a passkey, best on two devices. After that, the password alone no longer opens the account.
- **Roles** and **Staff:** what people may do, at which locations, and their limits for discounts and refunds.
- **Security:** the limit for cash refunds, where messages go, and changes that are waiting. After the first sale, sensitive changes wait 24 hours, and the owner can stop them.

### Messages to the owner

Warnings must reach you outside the shop, so the server needs a mail account. Set it with environment variables, and never write the password into a file of the repository:

| Setting | Meaning |
|---|---|
| `Mail__Host`, `Mail__Port` | The SMTP server. The port is 587 if you leave it out |
| `Mail__User`, `Mail__Password` | The account at the mail provider |
| `Mail__From` | The address of the sender |

Without these settings, messages only show up on the page "Security", and customers get none.

Customers who leave an email address with their order get messages about it from the same account. On the page "Shop settings", under "Messages to customers", the owner chooses the language and which messages go out. The page of an order shows what was sent. The same mail server sends the codes with which customers sign in to the web shop, if the owner turns that on under "Customers can sign in".

Backups, restoring them, and what to do after losing every device: [docs/OPERATIONS.md](docs/OPERATIONS.md).

## Let an AI assistant prepare changes

An assistant can read the configuration and write drafts. Only you can approve and publish them.

1. On the page "Configuration", turn on "AI assistant". Approve and publish the draft.
2. On the page "AI", choose "Connect an AI" and create a key. It is shown once.
3. The same page shows how to connect Claude Code, Cursor, VS Code, Codex or another AI, with a text to copy, and lists everything that an AI can do. In short: connect your assistant to the MCP server `http://localhost:5080/api/mcp` with the header `Authorization: Bearer <key>`. For Claude Code:

   ```bash
   claude mcp add --transport http anyshop http://localhost:5080/api/mcp --header "Authorization: Bearer <key>"
   ```

4. Ask for something, such as "prepare a product type for comics". The assistant answers with a link to the draft.

## Make your own rules

On the page "Shop rules", choose a template such as "Buy 2, get 1 free" or "Check the age", change what you like and save the draft. Once you publish it, the rule holds at the counter, in the web shop and on tills without a connection. The page also shows what the rule would have done to your last orders.

A rule can also need a code, such as WELCOME10, with a limit for all orders and for each customer. Customers enter it in the cart, and cashiers at the counter. Tills without a connection do not know codes.

## Use it in Vietnamese

The application speaks the language of your browser. Change it at the top of every page, next to the switch for light and dark.

## Give your books to the accountant

On the page "Books", choose the form of your country and a month, a quarter or a year, and download the file for Excel. Write down rent, wages and other costs on the page "Expenses" first. The numbers come from the records of the shop. The forms are only suggestions that nobody has verified, so let an accountant check them before you hand anything in.

## Sell without a connection

1. On the page "Till without a connection", ask for it. The owner allows it on the page "Offline sales".
2. The browser now saves the prices every few minutes. When the internet is gone, the application still opens and sells for cash.
3. The sales are sent by themselves later. If something does not fit, such as a price that changed in the meantime, it shows up on "Offline sales".

To try it, use the built application (`npm run build` and `npx vite preview` in `web/`), because the development server does not save it in the browser. Then turn on "Offline" in the network tab of the browser's developer tools. A real shop needs HTTPS for this, as browsers save applications only then.

## Let an AI watch the stock

An AI employee does one job by itself. This one works on a computer of yours and suggests what to order again.

1. On the page "AI", add an AI to the job "Suggest what to order again". Its key is shown once and is valid for at most 14 days.
2. Give the key to an AI, for example to Claude Code every night with cron. `ops/work.sh` reaches only the work of this key, so a product with a malicious name cannot make the AI send the key elsewhere:

   ```bash
   ANYSHOP_WORKER_KEY=... claude -p 'Run "ops/work.sh GET /api/work/reorder" and do the job it describes. Send every request with this script.' --allowedTools "Bash(ops/work.sh:*)"
   ```

3. Decide on the page "What to reorder". Copy the accepted ones as a list for the supplier, and mark them as ordered.

The worker sees products, stock and sold quantities. It sees no customers, orders, prices or costs. If it does more than its limits allow, it is locked and you get a message.

## Ask an AI to design the web shop

People write what they want in the designer, on the tab "Ask AI". An AI employee changes the draft, and the preview changes in front of them. Only a person publishes.

The simple way: on the page "AI", the owner adds an AI to the job "Design the web shop", gives it a name, chooses a provider and a model, and enters a key. There can be up to ten of them. A local AI such as Ollama needs no key, see `docs/OPERATIONS.md`. The same page shows every step of what they do and did. The server needs `Secrets:Key` for that. The provider sends the bill.

The other way is an AI on a computer of your own. It can also look at pictures of the page:

1. On the page "AI", add an AI to the job "Design the web shop" and choose "On your computer".
2. On a computer with this repository, prepare the browser that takes the pictures for the AI, once: `npm ci` and `npx playwright install chromium` in `web/`.
3. Let it wait for wishes. It starts Claude Code only when somebody asks for something:

   ```bash
   ANYSHOP_WORKER_KEY=... ops/design-worker.sh
   ```

   Whoever may prepare a design tells this AI what to do, so run the script as a user of its own on that computer. The server needs `Secrets:Key`, or the AI gets no link to look at.

   For a real shop, also set `ANYSHOP_URL` and `ANYSHOP_WEB` to its address. The script takes the command of another AI as its arguments.

An AI assistant that you talk to can do the same through MCP: it changes parts of a draft, adds pictures and gets a link that shows the draft. Open the draft in the designer to watch it.

## Test it

The server tests need a PostgreSQL user that may create databases. Every test class gets its own database and drops it afterwards.

```bash
export ANYSHOP_TEST_DB="Host=localhost;Username=anyshop;Password=anyshop;Database=postgres"
dotnet build
dotnet test --no-build
```

The browser checks start the application by themselves on other ports and in their own database, `anyshop_e2e`. They use the AI agent account, and an owner that exists only there to approve drafts:

```bash
cd web
npx playwright install chromium
npm run e2e
```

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
