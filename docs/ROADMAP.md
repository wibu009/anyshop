# Roadmap

Work from top to bottom. A milestone is finished only when its acceptance check passes. Do not run a real shop or expose the application to the internet before milestone 4 is complete.

## Milestone 1: Sell one book

The goal is one thin, working path. It may look plain.

- [x] Create the .NET 10 solution, PostgreSQL migrations and React app
- [x] Add simple cookie sign-in with an owner account created from local settings on first run
- [x] Seed a separate AI agent account and AI Sandbox location, for local development only (see `.claude/rules/ai-agent-accounts.md`)
- [x] Create a `Quantity` product type with custom attributes
- [x] Create a product with one variant, using a form generated from those attributes
- [x] Receive stock with a unit cost at a chosen location
- [x] Sell at the counter for cash
- [x] Return a sold item in resellable condition and refund the cash
- [x] Record the actor on orders, payments, refunds, returns, receipts and movements
- [x] Run build and tests in GitHub Actions with PostgreSQL
- [x] Add setup, run and test commands to `README.md` and `CLAUDE.md`

**Not in this milestone:** tax, discounts, shifts, reservations, serial numbers, drafts, MCP, page builder and web shop. Until shifts exist, a cash refund does not need an open shift. Until partial returns exist, a return takes back whole order lines, puts them back at the location that sold them, and refunds them in cash at the same time.

**Acceptance check**

1. Create a "Book" type with an "Author" attribute, then add one book.
2. Receive 10 copies at a cost of 50,000 VND. Sell 1 for 80,000 VND. Stock shows 9.
3. Change the price to 90,000 VND, then receive 10 more at 60,000 VND. The old order still shows a price of 80,000 and a cost of 50,000.
4. Return the sold copy. Stock shows 20, the order is still completed, its payment status is `Refunded`, and every movement is still in the ledger. Returning it again fails.
5. The developer and AI accounts can both sign in, and records show which one acted. The seeder leaves an existing developer account unchanged. The application refuses to start with AI accounts enabled outside Development.
6. Automated tests cover edge cases 1 to 6 and 8 in `BUSINESS_RULES.md`, and rebuild stock levels from the ledger.

## Milestone 2: Safe configuration

- [x] Drafts, validation, preview, approval, publishing and rollback
- [x] Move product types and feature toggles to this path
- [x] Audit log
- [x] MCP server that can create drafts but cannot approve or publish them

**Acceptance check:** an AI assistant drafts a new product type through MCP, the owner previews and publishes it, and then rolls it back. Publishing through MCP fails, and so does publishing a draft edited after approval.

## Milestone 3: Three shops, one code base

- [x] Variant generation from options such as size and color
- [x] `Serial` tracking for phones
- [x] Tax and discounts
- [x] Suppliers and stock counts
- [x] Barcode search, cash shifts and receipts
- [x] Partial returns, damaged goods and exchanges
- [x] Book, clothing and phone presets, complete enough to start selling without further setup

**Acceptance check:** all three presets can receive, sell and return an item with no code changes between them. Edge case 7 passes, and a shift's expected cash matches its sales and refunds.

## Milestone 4: Account protection

- [x] Staff roles, location access and limits
- [x] Passkeys, delayed sensitive changes and owner notifications
- [x] Backup and a tested restore

**Acceptance check:** each stolen-account case in `SECURITY.md` that applies so far has an automated test showing that the damage limit holds.

## Milestone 5: Web shop

- [x] Search, cart, guest checkout and order tracking
- [x] New interface design for the web shop, counter and admin, following "Look and feel" in `CUSTOMIZATION.md`
- [x] Page builder and themes on the draft path
- [x] Pictures for products and pages, and videos from YouTube or Vimeo
- [x] A finished look for each preset
- [x] Stock reservations that expire
- [x] Cash on delivery and manually confirmed bank transfer QR
- [x] Bot limits on public endpoints

**Acceptance check:** the web shop and the counter sell from the same stock without overselling, and a failed delivery returns stock only after the goods arrive.

## Milestone 6: Payment gateways

- [x] Outbox, gateway contract and contract tests
- [x] One sandbox gateway, set up from the UI: VNPAY, with a simulator that plays it on the developer's computer

**Acceptance check:** edge cases 9 and 10 pass against the sandbox gateway, and saved keys cannot be read back.

## Milestone 7: AI workers

- [x] AI worker accounts with one job, one responsible person and short-lived keys
- [x] Per-job limits that lock the worker when exceeded
- [x] A first worker that suggests what to reorder

**Acceptance check:** the worker does its job, cannot read customer data, and is locked when it exceeds its limit even though its key is valid.

## Milestone 8: Offline counter sales

- [x] Tills that the owner allows, with a saved price list of limited age
- [x] Selling for cash without a connection, also after the browser was restarted
- [x] Sending the sales later, once each, with a list of everything that does not fit
- [x] Online orders whose goods are gone wait for a decision

**Acceptance check:** the internet is cut in a real browser, the till sells and is reopened, and every sale arrives once when the connection is back. Edge case 11 passes, and a sale of a blocked till stays out of the books until a person decides.

## Milestone 9: Reports

- [x] Sales by day and by product: net sales, gross profit, returns, discounts and tax
- [x] Money by payment method, and closed cash shifts
- [x] The stock with its value, and what was not sold for a long time
- [x] The time zone and the start of the day are settings, and every table can be downloaded for a spreadsheet

**Acceptance check:** the total, the days and the products of a report add up to the same amounts, also after returns and with a damaged piece. A sale after midnight counts on the day that the shop has chosen, and people without the permission see no costs.

## Milestone 10: An interface that nobody mistakes for a template

- [x] The admin area: sections with tabs instead of a long menu, a page "Today" with the sales and what there is to do, and a till with tiles, a cart and usual amounts of cash
- [x] The web shop: drawn covers for products without a picture, more openings, frames, patterns, edges and motion
- [x] New blocks: free canvas, picture with products, before and after, countdown, price list, steps and giant word
- [x] 20 looks and 8 start pages for very different customers and goods, a palette from one color, and "Surprise me"

**Acceptance check:** somebody in a hurry gets a finished start page with two clicks. Somebody who likes to play drags a sticker in the preview and finds it there after publishing. Every ready look, and every palette from one color, can be read.

## Milestone 11: The shop changes its clothes by itself

- [x] Events such as the Lunar New Year or 11.11: a look, a start page and an announcement with a first and a last moment. A person approves them once, and the shop changes and goes back by itself. The designer shows the shop as it is during the event
- [x] Sale prices for an event, by product or by kind of product. The server decides them, and they end with the event
- [x] What goes well together, on the page of a product and in the cart, and how much is missing until the delivery is free

**Acceptance check:** an event that was approved a week before starts and ends without anybody. An order one second after the end has the normal price. Rolling back the configuration also ends the event.

## Milestone 12: An AI that sees what it designs

- [x] The AI assistant finds and adds pictures, and gets a link that shows its draft for a short time without an account, so it can look at it
- [x] A draft that is open in the designer changes at once when the AI changes it
- [x] "Ask the AI" in the designer: a person writes a wish, and an AI worker prepares the draft

**Acceptance check:** a person asks for another look in their own words, watches the preview change, and publishes it. The AI cannot publish, and its link shows nothing else.

## Milestone 13: An AI designer with a key

- [x] The owner enters the key of an AI provider, and the server does the wishes from "Ask AI" itself, without another computer
- [x] Claude, OpenAI and every provider that works like OpenAI. The key is tried before it is saved, encrypted, and never shown again
- [x] A limit for wishes in a day and for rounds in a wish

**Acceptance check:** an owner who knows nothing about scripts enters a key, writes a wish and sees the draft change. A wrong key is explained. After the limit, nobody asks the provider any more.

## Milestone 14: AI employees, and a guide for connecting an AI

- [x] A guide in the admin area for Claude Code, Cursor, VS Code, Codex and other AIs, with a text to copy that already has the address and the new key
- [x] The list of what an AI can do comes from the server, so it is always right. Next to it: what one can ask for, and what an AI can never do
- [x] An AI that connects learns from the server how to work here
- [x] Several AI employees, each with a name, a way of working, a provider, a key and a limit. People choose who does a wish, or leave it to whoever is free. An employee can have a break
- [x] One page "AI", sorted by what an AI does for the shop: design it, suggest what to order again, or set it up in a chat
- [x] People watch every step of an AI while it works, and the owner sees what all of them did and how much they used
- [x] A local AI such as Ollama or LM Studio, without a key
- [x] A list of well-known providers with their models: Claude, OpenAI, Gemini, DeepSeek, Qwen, Kimi, GLM and MiniMax. The server can load all models of a key from the provider
- [x] AIs work for the shop only: a wish about anything else gets a no after one question

**Acceptance check:** the text from the guide connects an AI, and the list of its tools is the one that the server has. Two AI employees do two wishes at the same time, and a wish for a program is declined.

## Milestone 15: The shop's own rules, without code

- [x] Rules with a when, an if and a then: place, days, hours and dates; price, pieces and different products of everything, one kind or one product; percentages, amounts, the cheapest piece free, free delivery, refusing, confirming and reminding
- [x] Templates for what many shops want, and a builder that says the rule in words and tries it on the last orders, together with the published rules, before anybody publishes it
- [x] The same rules at the counter, in the web shop, in exchanges and on a till without a connection. Orders and receipts show what they did
- [x] Rules are configuration: drafts, approval, versions and a way back, also for an AI assistant

**Acceptance check:** the owner makes "three for two" and "check the age" from templates and publishes them. The next sale is cheaper, and the cashier cannot finish it without the confirmation. Bringing back a part of the goods refunds exactly their share. An independent program, the server and a till agree on 300 random cases to the last unit.

## Milestone 16: Books for the accountant and the tax return

- [x] Books of sales, purchases, expenses, money and goods, straight from the ledgers, with a link from every sale to its order
- [x] One file for Excel with all of them, and figures such as profit and the tax to pay
- [x] Forms for several countries as plain data: an international one, three for Vietnam, and the United Kingdom, the European Union, the United States, Singapore, Japan and Thailand. All of them say that nobody has verified them
- [x] A shop changes titles, columns, rates and limits of a form, or makes one for another country, without code
- [x] Expenses, which are reversed and never changed
- [x] Closing the books of a period, and a warning if something changed afterwards

**Acceptance check:** the books of a month with returns, broken goods, tax, a delivery and expenses add up to the same amounts as the reports, the stock and the drawer. The file opens in a spreadsheet and has the warning on every sheet. After closing, an expense for that month is refused, and a late sale shows up as a difference.

## Milestone 17: Room to grow

- [x] Several servers can work side by side on one database: sessions, passkeys, limits, background work and starting together
- [x] An address where a load balancer asks whether a server works
- [x] A list of the web shop looks up the stock of the products on the page, not of the whole shop
- [x] What to change for a bigger computer or for more servers (`docs/OPERATIONS.md`)

**Acceptance check:** three servers start at the same moment on an empty database. Somebody signs in on one and works on the others. One server asks for a passkey and another one gets the answer. A limit counts the tries on all of them.

## Milestone 18: Vietnamese and English, light and dark

- [x] Everything that people see in the admin area, at the counter and in the web shop has a Vietnamese and an English text, also what the server says
- [x] The language of the browser counts first, and a switch on every page changes it
- [x] Light and dark with one click, in the admin area and in the web shop. The dark colors of a shop come from its accent, so everything can be read
- [x] `npm run lint` fails if a text or a refusal of the server has no translation
- [x] The books of Vietnam describe everything in Vietnamese, also in the file

**Acceptance check:** somebody with a Vietnamese browser signs in with a wrong password, reads why in Vietnamese, signs in, changes a setting, turns the page dark and switches to English. A visitor of the web shop does the same without an account, and both choices are there at the next visit.

## Milestone 19: Pay at the counter the way customers pay

- [x] Bank transfer with a VietQR code at the counter, alone or together with cash
- [x] A permission of its own, because whoever takes a transfer has to look at the bank account
- [x] Refunds of counter sales to a bank account, with the same approval as for online orders
- [x] Sales that wait while the next customer pays

**Fits with:** exchanges, online orders that are picked up, sales without a connection, receipts, cash shifts, the money report, the books, roles and the removal of personal details.

**Acceptance check:** a sale waits, survives a reload and is finished later. A customer pays a part by transfer and the rest in cash. The drawer only expects the cash, while the shift, the report and the bank book show the transfer. The goods come back, and a second person approves the refund to the bank account. The same payment works without a connection.

## Milestone 20: Shops with several places

- [x] Add, rename and close locations without touching the server
- [x] Move goods between locations in two steps: sent and received (rule 3.7)
- [x] Take goods back at another location than the one that sold them

**Fits with:** serial numbers, reservations, stock counts, reorder suggestions, the stock report, the goods book, staff who work at one place, tills without a connection and the location of the web shop.

**Acceptance check:** the owner opens a second shop and sends five books and a phone there. In between, nobody can sell them. One book gets lost on the way. Both places, the ledger and the goods book add up, and a location with goods or an open shift cannot be closed.

## Milestone 21: Where is my order

- [x] A date on which the goods should arrive, from the moment of ordering, and a new one when something changes
- [x] Every step of the way with its time and place, written by the shop, the carrier or the person who delivers
- [x] A map for deliveries by the shop itself: the person who delivers shares the position of their phone
- [x] A connection for carriers that report their steps, with a simulator

**Fits with:** the page of the customer, guest tracking and its secret link, shipments, cash on delivery, failed deliveries, locations, roles, the removal of personal details, languages and the design of the web shop.

**Acceptance check:** a customer sees when the goods should arrive, follows them from the shop to the door on a map, and sees a new date when the delivery is late. The position is gone after the delivery, and nobody without the link ever sees it.

## Milestone 22: Money that moves between accounts

- [x] Cash taken to the bank, payouts of a gateway with their fee, and payments to suppliers
- [x] What the shop owes each supplier, from its goods receipts and payments
- [x] Goods that go back to a supplier

**Fits with:** cash shifts, expenses, goods receipts, stock and cost, the money report, all forms of the books and closed periods.

**Acceptance check:** after a month with receipts, payments to suppliers, a bank deposit and a payout, the balance of the bank book is the balance of the bank statement, and nothing counts twice.

## Milestone 23: Customers

- [x] A customer at the counter with name and phone number, and everything they bought there and in the web shop
- [x] Customers who pay later, with a limit and a list of who owes what

**Fits with:** online orders, returns, exchanges, held sales, sales without a connection, the rules of the shop, permissions for contact details and their removal, the money report and the books.

**Acceptance check:** a customer buys in the web shop and at the counter, and both are in one history. They pay a part later, bring goods back, and ask the shop to forget them.

## Milestone 24: Bring your products along

- [x] Categories, in the admin area and as a filter in the web shop
- [x] Import and export of products and prices as a spreadsheet, with a preview of what changes
- [x] Labels with barcodes and prices to print

**Fits with:** product types, attributes and variants, serial numbers, opening stock and its cost, the price history, the tools of AI assistants and the blocks of the web shop.

**Acceptance check:** a shop brings 500 products with variants from a file with some mistakes, sees every mistake with its line, corrects them, imports the file twice without a duplicate, and prints labels that the counter can scan.

## Milestone 25: A studio for the web shop

- [x] The designer has the whole screen: tools on the left, the real shop on the right, on a phone, a tablet or a computer
- [x] Changes right on the page: click a text and write, move, copy and remove a block, add one exactly there
- [x] Blocks and ready pages are chosen by a picture, looks by a small shop, and the list is sorted by dragging
- [x] Ready shops and pages begin in the language of the person who chooses them

**Fits with:** drafts, approvals and versions, events and their start pages, the AI that designs, undo, and work that is not saved.

**Acceptance check:** somebody who has never seen the designer takes a ready page, changes a title on the page itself, puts a block between two others and changes their order, without reading a manual and also on a phone.

## Milestone 26: Real carriers

- [x] Connect GHN and GHTK with the keys of the shop's own account
- [x] The fee and the expected day of arrival come from the carrier while the customer orders. GHTK only says the day after the order, so before that it comes from the settings
- [x] Products have a weight, also in the import and the export, and customers choose the province and the ward from lists
- [x] One click orders the pick-up, saves the tracking code and prints the label of the carrier
- [x] The carrier reports every step by itself, and its cash on delivery is owed as before

**Fits with:** delivery methods and fees, shipments, the journey of an order, cash on delivery and payouts, failed deliveries, secrets, the test and real environments of payment gateways, and own deliveries.

**Acceptance check:** against a simulator that answers like the carrier's documentation, a customer sees the carrier's own fee and day, the shop sends the order with one click, and every report of the carrier shows up for both, also if a message arrives twice or an answer gets lost.

## Milestone 27: Orders that the staff take

A customer writes a message or calls, and somebody of the shop makes the order.

- [x] Staff make an order for delivery or pickup, with the same prices, fees, days, reservation and carriers as the web shop
- [x] Where the order came from, such as a call or a message, and who took it
- [x] A link for the customer to follow and pay the order

**Acceptance check:** somebody writes down an order for a customer who sent a message, and the customer follows it with the link, also while the web shop is closed.

## Milestone 28: Messages to customers

- [x] An email when an order is placed, paid, sent, delivered, cancelled or refunded, in the language of the shop
- [x] The owner chooses which messages go out. A lost connection never sends one twice or stops a sale

**Acceptance check:** a customer orders with an email address and gets one message for every step until the goods arrive. A mail server that is away holds up neither an order nor a carrier.

## Milestone 29: Coupons

- [x] Coupons with a time, a limit and conditions, at the counter and in the web shop

**Acceptance check:** a customer uses a code in the web shop and at the counter until its uses are gone.

## Milestone 30: Ready for the open internet

- [x] A second step after the password: an authenticator app with recovery codes, which a role can demand
- [x] A list of the devices on which an account is signed in, with an end for each and a message about a new one. A session ends after 30 days
- [x] No passwords that everybody tries first
- [x] Headers that tell browsers what a page may do, and a ready configuration for the web server
- [x] An emergency stop for the owner: everybody signs in again, and refunds and settings wait while selling goes on
- [x] What one account did, and a message about unusual refunds and discounts
- [x] The audit log also goes to a storage that nobody in the shop can change
- [x] Automatic checks for unsafe packages and code
- [x] Steps to follow after a break-in

**Acceptance check:** a role demands a second step, and somebody with it adds an authenticator app, signs in on a second device, ends the first one, and gets in with a recovery code. The owner stops everything at once while a cashier goes on selling, sees what the stolen account did, and starts again.

## Milestone 31: Small cafés and food stalls

- [x] Things that are made when somebody orders them, so they need no stock
- [x] Choices for a line, such as a topping with its price, less ice, and a note
- [x] A table or a number on an open order that grows until the guests pay
- [x] A slip or a screen for whoever makes the drinks
- [x] Recipes that take ingredients out of stock
- [x] Ordering with a code on the table

**Acceptance check:** a guest orders a milk tea with a topping at table 4, orders another one later, and pays both together. Whoever makes them sees each one once, and the ingredients leave the stock.

## Milestone 32: Points and gift cards

- [x] Points that a customer earns and spends, and that a return takes back
- [x] Gift cards as money that the shop owes, never as a discount

**Acceptance check:** a gift card is sold, spent in two orders and shown in the books as a debt until then. Points are earned, spent, and taken back with a return.

## Milestone 33: Found and shared

- [x] Title, description and picture of every page for search engines and shared links, and a site map

**Acceptance check:** without running a script, the address of a product answers with its name, description, picture and price. The site map lists what everybody can see and nothing else, and a closed shop tells search engines to stay away.

## Milestone 34: Electronic invoices

- [x] A connector for a provider, with a simulator. Corrections refer to the original (rule 10.3)

**Acceptance check:** a sale gets one invoice, also if the answer of the provider gets lost. A return takes goods off with an adjustment, and a wrong company is replaced. Both name the original, and nobody can change an invoice that is issued.

## Milestone 35: Sale by weight and length

- [x] Quantities with decimals per product, in stock, sales, returns, reports and labels of a scale

**Acceptance check:** 0.35 kg of something is received, sold with the label of a scale, bought in the web shop, taken back in part and counted. Stock, money and books agree to the gram, and nobody can sell half a book.

## Milestone 36: Batches and expiry dates

- [x] Goods with a batch and a date, what expires first is sold first, and nothing expired is sold

**Acceptance check:** two batches arrive, a sale takes the one that expires first, and a return puts it back there. The next day after its date, nobody can sell the rest of it, at the counter or in the web shop, and somebody writes it off. The shop finds every order that got something of a batch.

## Milestone 37: Bundles, deposits and pre-orders

- [x] Bundles that take their parts out of stock
- [x] Orders with a deposit, and orders for goods that are not there yet

**Acceptance check:** a gift box with a book and two pens is sold at the counter and in the web shop. The parts leave the stock, the box is sold out with its last part, and a return brings the parts back. A customer orders a book that comes next week and pays 30 percent. The goods arrive, the first order gets them, and the customer pays the rest at the counter.

## Milestone 38: Warranty and repairs

- [x] Warranty by product and serial number, and repairs from intake to handover

**Acceptance check:** a phone is sold with a warranty of 12 months. The counter finds it by its serial number, takes it in, and prints a slip with a code. The customer follows the repair with the code. A part leaves the stock at the cost of the shop, and the phone goes back for free. Something that was bought elsewhere is taken in too: the customer agrees with the price on the page, and pays with a normal sale that ends the repair.

## Milestone 39: Groups and wholesale prices

- [x] Customer groups, prices per group and quantity, and prices per location

**Acceptance check:** resellers pay 10 percent less, and a shirt has a price of its own for them. Everybody pays less from 10 shirts on, in all sizes together, and the web shop says so. A second location sells it for more. The same shirt costs each of them what it should, at the counter, in an order by phone and in the web shop.

## Milestone 40: Accounts of customers

- [x] Sign-in for customers, with their orders, addresses, wish list and points
- [x] Reviews by people who bought the product, approved by the shop

**Acceptance check:** a visitor puts a mug on the wish list, signs in with the code from an email and orders the mug. On another device, the same address brings back the order, the address and the wish list. At the counter, the customer shows a code, and from then on the account has the points and prices of that person. When the mug has arrived, the customer writes a review, somebody of the shop reads it, and only then does the web shop show it with its stars.

## Milestone 41: Marketplaces

- [x] Shopee and TikTok Shop: products, stock and orders, with simulators

**Acceptance check:** the owner agrees at the marketplace, and what has the same SKU belongs together. A sale at the counter changes the stock there. Somebody buys two things at the marketplace, one of them unknown here. The first is an order here by itself, and the second as soon as somebody says what it is. The parcel leaves, the customer keeps it, and the marketplace owes the money. An order that is cancelled there gives its goods back.

## Milestone 42: Commission and working hours

- [ ] Commission by sale, and clocking in and out

## Milestone 43: Languages, card terminals and bad debts

- [ ] Names, descriptions and pages in several languages
- [ ] Cards at a terminal of the bank, as a way to pay at the counter
- [ ] Writing off a debt that nobody will pay

## Later

- Remaining toggles and plugins from `FEATURES.md`

Not planned: big restaurants with floor plans, reservations and several kitchens, appointments, and hotels. They need other software.
