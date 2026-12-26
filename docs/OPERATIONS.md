# Operations

What the person who runs the server has to do. The scripts are in `ops/` and need `psql`, `pg_dump` and `pg_restore` of the same or a newer version than the database server.

## Back up

```bash
DATABASE_URL='postgresql://anyshop@localhost:5432/anyshop' BACKUP_DIR=/var/backups/anyshop ops/backup.sh
```

Put the password of the database into the file `~/.pgpass` (one line: `localhost:5432:*:anyshop:<password>`, readable only by you). In an address, every user of the server could see it while a script runs.

Run it every day, for example with cron, and look at the result. It writes a dump and a checksum, checks that the dump is readable, and deletes files that are older than 30 days.

- **Keep a copy somewhere else.** Set `BACKUP_COPY_COMMAND` to a command that uploads the file to storage which the shop's own account cannot delete from. A backup on the same server does not survive a break-in or a broken disk.
- **Encrypt it.** A backup contains orders, email addresses and password hashes. Create a GnuPG key on your own computer, copy only the public half to the server, and set `BACKUP_PUBLIC_KEY_FILE` to it. Then nobody on the server can read the backups. Keep the private key safe: without it, you cannot read them either.

## Payment gateways and other secrets

The keys of a payment gateway are saved encrypted. Make the key for that once, and give it to the server as an environment variable or with another way that keeps it out of files in the repository:

```bash
openssl rand -base64 32
```

- The setting is `Secrets__Key`. In Development, the application makes one by itself, outside the repository.
- **Keep a copy, but not next to the backups.** A backup with this key opens the secrets, and whoever has both can sign in as anybody. A backup without it still restores the shop, and you enter the keys of the gateway again. Authenticator apps stop working too, as after a change of the key.
- To change it, set the new one, start the application, and enter the keys of the gateway again. Everybody has to sign in again. The server cannot check the codes of authenticator apps any more: people use a passkey or a recovery code and set up the app again, and the owner resets the sign-in of staff who have neither. So add a passkey to the account of the owner first. Until the keys of the gateway are there, nobody can pay online, and refunds of earlier payments need the portal of the gateway.

In the portal of VNPAY, enter the address from the page "Payment gateways" as the IPN URL. It must be reachable from the internet over HTTPS. The addresses that the server calls can be changed with `Gateways__Vnpay__Sandbox`, `Gateways__Vnpay__LivePage` and `Gateways__Vnpay__LiveApi`. Compare the last two with what VNPAY gives you before you go live.

A message of a gateway that did not arrive is no problem: the server asks by itself after 2 minutes. `outbox_messages` shows such work. A row without `done_at` and with many `attempts` needs a look, and `last_error` says what kind of error it was. New work begins at once, and work of another server within 3 seconds. Each server does 8 things at the same time, most of which wait for an answer from outside. If the oldest open rows are minutes old while nothing outside is broken, raise `Outbox__Lanes` (4 to 64), or start another server. All lanes share the connections of the server to the database, so stay well below `Maximum Pool Size`. Emails have a limit of their own: each server sends 3 at the same time, whatever the number of lanes is. Finished work is deleted after 30 days.

## GHN and GHTK

1. Register at the carrier, and add the place where it fetches your goods there. Both have a test system with an account of its own: GHN on `developer.ghn.dev`, and GHTK on `khachhang-staging.ghtklab.com`.
2. Make a token: at GHN on `developer.ghn.vn` under "Manage token", at GHTK in the API settings of your shop. The token of GHTK needs the rights to create orders, to calculate fees and to read the status. The server needs `Secrets:Key` to keep it.
3. On the page **Carriers**, the owner chooses the system, enters the token, and chooses the place. A token that does not work is refused at once.
4. Enter the address from that page as the webhook in the portal. It must be reachable from the internet over HTTPS. Without it, the shop asks every 20 minutes.
5. Give your products a weight, on their page or with the import. In the settings are the usual weight of a piece, the usual size of a parcel, and the delivery fee for the case that no carrier answers.

- The carrier takes the fee from the shop, and customers pay it to the shop with their order. The goods are insured for their value, at GHN up to 5,000,000 VND.
- The server must be allowed to call `online-gateway.ghn.vn` and `services.giaohangtietkiem.vn`. The addresses can be changed with `Carriers__GhnLive`, `Carriers__GhnSandbox`, `Carriers__GhtkLive` and `Carriers__GhtkSandbox`. If you limit the token of GHN to some IP addresses, add every server.
- When a token is over, the page and the orders say so. Enter a new one of the same account there, and everything that is on the way goes on. The same helps after a change of `Secrets:Key`. Disconnecting is only for the end: nobody follows the open parcels any more.
- `outbox_messages` with the kind `carrier-booking` shows the work with the carriers, and the log says why a carrier gave no usable answer.
- If the customer takes only a part of the goods, the shop only notices that the carrier collected less. The rest comes back under another code of the carrier, so look in its portal.

**This was only tested against a simulator** that answers like the documentation of both carriers in December 2026. The documentation of GHTK contradicts itself in some places, such as how to cancel a parcel and which fields of the pick-up are needed. Begin with the test system, cancel a parcel there, send one real parcel to yourself, and compare the fee, the weight, the cash and the label before you let customers use it.

## Marketplaces

1. Make an app at the marketplace. Shopee: open.shopee.com, "App List". TikTok Shop: partner.tiktokshop.com, "App & Service", with `https://<your shop>/admin/` as the redirect URL. Both have to approve an app before it works with a real shop.
2. On the page **Marketplaces**, the owner enters the number and the key of the app and agrees at the marketplace. The server needs `Secrets:Key` to keep them, and `Shop:WebUrl` has to be the real address, because the marketplace sends the owner back there.
3. Give the listings there the same SKU as here, or choose the product on the page.

- The server asks every minute, so no address has to be entered for messages. It reads the listings every 6 hours, or at once with the button.
- It must be allowed to call `partner.shopeemobile.com`, or `open-api.tiktokglobalshop.com` and `auth.tiktok-shops.com`. The addresses can be changed with `Marketplaces__ShopeeLive`, `Marketplaces__ShopeeSandbox`, `Marketplaces__TikTok` and `Marketplaces__TikTokTokens`.
- The consent ends after some time, at Shopee after at most a year. The page says so, and the owner agrees again there. Nothing gets lost: orders that arrived in between come afterwards.
- `outbox_messages` with the kind `marketplace-sync` shows the work, one row for each marketplace. A round takes orders, sends stock and reads the list, and ends after about two minutes. A big shop needs several rounds for its list. If the server stops in the middle of one, the next begins at most eight minutes later.
- If the answer with new tokens gets lost, the owner has to agree again, because the old ones work only once.
- If a request is refused although the tokens are new, the app misses a right, or the marketplace does not know the address of this server. The page shows what the marketplace says.
- Unsent orders from before the connection are not in the stock here. Send them first, or keep back as many pieces.
- What AnyShop does not do: make listings, change prices, print the labels of the marketplace, or answer returns and chats there. Take a return after the end of an order in on its page. The next payout is then expected to be smaller, and nobody here owes the customer.
- TikTok Shop with several warehouses refuses the stock, because AnyShop sends one number for all.
- A piece that a customer is still paying for is reserved at the marketplace and not here. Keep back one or two pieces if you often sell the last one. If somebody changes the stock there, it is corrected with the next list.
- After a restored backup, press "Ask again now" for each marketplace, and agree again if the page asks for it.
- Marketplaces hide phone numbers. If one of their customers asks to be forgotten, find the order by its number there and remove the contact on its page.

**This was only tested against a simulator.** The official documentation could not be opened while it was built (December 2026), so the requests follow public clients that are made from it: `@congminh1254/shopee-sdk` 2.18.0, `tiktok-shop-api` 0.1.1 and `tiktok-shop` 2.0.0 on npm. Before the first real order, connect a test shop, and compare prices, stock and the way of one order, above all of a bundle deal at Shopee and of a parcel that comes back from TikTok.

## Other carriers that report by themselves

The owner connects any other carrier on the page **Carriers**, with the same name as on the shipments and a secret of at least 24 characters. The page then shows the address for the messages. Each message is a `POST` with JSON:

```json
{ "id": "0193d2f5-7c1e-7b7a-9d5c-0a4d3c1b2a10", "trackingCode": "FP1", "step": "AtPlace", "place": "Da Nang", "note": "Words for the customer", "arriveUntil": "2026-12-28" }
```

- `id`: a new UUID for every message. The same one again changes nothing, so the carrier can repeat it after a lost answer.
- `step`: `AtPlace`, `OutForDelivery`, `Delayed`, `Delivered`, `Failed` or `TryAgain`. `Delivered` does the same as reporting it in the shop: the cash that the carrier collected is owed from then on.
- `place`, `note` and `arriveUntil` are optional. The note of a failed delivery stays in the shop.
- `X-AnyShop-Time`: the time in seconds since 1970. More than ten minutes of difference are refused.
- `X-AnyShop-Signature`: HMAC-SHA256 of `<time>.<body>` with the secret, as hexadecimal digits.

The answer is 204 if the message counts, 403 for a wrong signature, 404 for an unknown tracking code, and 400 for a message that cannot be read. After a change of `Secrets:Key`, the page says which carriers have to be connected again. `ops/carrier-demo.sh` plays a carrier, so you can try it without one.

A carrier with a format of its own needs a small service in between that translates its messages, or a class like `GhnCarrier`.

## Electronic invoices

1. Get an account at Viettel SInvoice, register a series at the tax office there, and ask for the right to use the web service.
2. On the page **Invoices**, the owner enters the user name and the password, and chooses the series. The server needs `Secrets:Key` to keep the password.
3. In the shop settings, decide whether every sale gets an invoice by itself, and after how many minutes.

- The server must be allowed to call `api-vinvoice.viettel.vn`. The address can be changed with `Invoices__Viettel`.
- `outbox_messages` with the kind `invoice` shows what waits. AnyShop asks for the invoice before it tries again, so a lost answer never makes a second one.
- If an invoice was refused, the owner gets one message, and the page and the order say why. Repair it there, or write it in the portal and give it up here.
- Every year needs a new series. Choose it on the page **Invoices**, and everything that was refused is tried again by itself.
- Disconnecting stops everything that waits. The same account can be connected again later, and then it goes on.
- Goods whose product type has no tax rate are sent as "not subject to value added tax" (`-2`). A form that begins with 2 has no tax rates at all.

**This was only tested against a simulator.** The official document of the web service could not be opened while it was built (December 2026), so the format follows a public client and guides. Before the first real invoice, compare these with the document of Viettel: the kinds in `getInvoiceTemplates`, the answers to a `transactionUuid` that was used already and to one that nobody knows (`searchInvoiceByTransactionUuid`), the signs of the amounts on an adjustment (`isIncreaseItem`), and the codes for goods without tax. Begin with a test account, and let an accountant look at an invoice, an adjustment and a replacement.

The law changed on 1 July 2026: Decree 254/2026/NĐ-CP and Circular 91/2026/TT-BTC take the place of Decrees 123/2020 and 70/2025. What AnyShop does follows summaries of them, and nobody with a license has checked it. AnyShop does not write one invoice for all small sales of a day.

## Search engines and shared links

The web server puts the title, the description and the picture of a page into the document, because most apps in which people share links run no scripts. `ops/Caddyfile` does it with `templates`. Another web server has to do three things:

- Replace the comment `<!--{ … }-->` in `index.html` with the answer of `/api/web-shop/head?address=<path and query of the page, encoded>`. If there is no answer within two seconds, send the page anyway. Send the address of the visitor in the header `X-Page-Visitor`, or all visitors share one limit. Never answer with a part of the page or with "not changed", because its content is not the one of the file.
- Pass `/robots.txt` and `/sitemap.xml` on to `/api/web-shop/robots.txt` and `/api/web-shop/sitemap.xml`.
- Set `Shop__WebUrl` to the public address, because all these addresses begin with it.

Tell the search engine once about `https://<your shop>/sitemap.xml`, for example in the Google Search Console. Apps remember what they saw at an address, sometimes for days, so an old picture can stay for a while.

## Maps

The pictures of the maps come from the free server of [OpenStreetMap](https://operations.osmfoundation.org/policies/tiles/), which is for light use. A shop with many deliveries needs another one: enter its address under **Shop settings**, "Pictures of the map". Sharing a position only works over HTTPS, or on `localhost`.

## A local AI

The AIs of the shop can use a model on a computer of your own, for example with Ollama or LM Studio. It needs no key and costs nothing, and nothing about the design leaves your network.

- Set `Ai__LocalAddress` to its address, such as `http://localhost:11434/v1` for Ollama or `http://localhost:1234/v1` for LM Studio. `localhost` is the computer on which the server runs. From a container, use the address of the computer instead.
- Then "Local AI" is in the list of providers on the page "AI". Only this setting can point into your network. An address that the owner types in the browser must be public.
- Take a model that can use tools. Give it a long context, because Ollama starts with a short one: `OLLAMA_CONTEXT_LENGTH=64000 ollama serve`.
- A wish may take an hour, because such a model can be slow.

## The web server

`ops/Caddyfile` serves the web app and `/api` from one address, gets the certificate for HTTPS, and sets the headers that protect the pages (see [SECURITY.md](SECURITY.md#what-browsers-allow)). Install [Caddy](https://caddyserver.com/docs/install), copy `web/dist` to the server, and start it:

```bash
SHOP_ADDRESS=shop.example.com WEB_FILES=/srv/anyshop caddy run --config ops/Caddyfile
```

Give the application `Shop__WebUrl=https://shop.example.com` and `Shop__TrustedProxies__0=127.0.0.1`, and let it listen only on this computer: `--urls http://127.0.0.1:5080`. Caddy adds the real address of a visitor to each request.

With another web server, copy the headers from that file. After a year without problems, you can add `includeSubDomains` to `Strict-Transport-Security`, if every part of your domain has HTTPS.

## A copy of the audit log

Somebody who breaks into the server or the database could also change the audit log. So send a copy to another place:

- `Audit__SendTo`: an address that begins with `https://`.
- `Audit__Key`: sent as `Authorization: Bearer <key>`. It should allow adding and nothing else.

Every minute, the shop sends what is new with `POST`: one entry as JSON in each line (`application/x-ndjson`), at most 500 entries and 1 MB at once, and the name of the shop in the header `X-Shop`. An entry with more than 500 KB, such as a very large draft, goes out without its values and with `"valuesLeftOut": true`. Most services that collect logs take this directly or with a small adapter. Every answer from 200 to 299 means that the entries arrived. Everything else means that they come again. The copy waits until all transactions that began earlier are over, so nothing is skipped. A transaction that somebody leaves open on the database server therefore holds it up. An entry can arrive twice: its `id` and `createdAt` are the same then. The first time, and after every change of the address, the whole log goes there. After restoring a backup, numbers can repeat with another time.

The entries contain names and email addresses of staff, prices, whole drafts, the totals of closed books, and the bank account of the shop when it changes. They contain no passwords and no keys. Use a separate account there, whose password is not on the server of the shop.

## Restore

1. Stop the application, so nobody sells into the old database.
2. Create an empty database and restore into it. The script refuses a damaged file and a database that has content:

   ```bash
   ops/restore.sh /var/backups/anyshop/<file> 'postgresql://anyshop@localhost:5432/anyshop_restored'
   ```

3. The script checks the books: stock against the ledger, orders against their lines, refunds against payments. `ops/check.sql` does the same for any database and changes nothing.
4. Point `ConnectionStrings__AnyShop` to the new database and start the application.
5. Everyone has to sign in again, and security changes that were waiting are cancelled. Look at the pages "Staff", "Roles" and "My account" at once: accounts that were closed and passkeys and authenticator apps that were removed after the backup are back, and so are used recovery codes.
6. Sales after the backup are missing, so compare the cash, and the payments and refunds in the portal of the gateway. The shop asks the gateway about every refund that was on its way before it sends anything again.

## Grow

One server is enough for most shops. On a computer with 4 cores that also ran the database and other work, the web shop answered more than 1,000 page requests a second, and a few hundred lists of products. Look at what is busy before you change anything.

**A bigger computer.** The application uses all cores and needs no setting for that. The database needs two:

- `shared_buffers` in PostgreSQL: about a quarter of the memory. The default of 128 MB is meant for very small computers.
- `Maximum Pool Size` in the connection string: how many connections one server opens at most, 100 if you say nothing. All servers together have to stay below `max_connections` of PostgreSQL, which is 100 by default, with a few left for backups. Each server opens up to 4 more for small notes beside its work. Two to four for each core of the database computer are plenty. More make it slower.

**More servers.** Start the same version several times behind a load balancer, with the same connection string and the same settings. Requests of one person can go to any server.

- `Secrets__Key` has to be the same everywhere. It also protects the keys for the sessions, which are in the database. Without it, every server knows only its own sessions, and people are signed out all the time.
- `Shop__TrustedProxies` needs the address of the load balancer, or its network, such as `10.0.0.0/24`. Otherwise all visitors look like one, and soon all of them reach the limit for requests together.
- The load balancer asks `/api/health`. The answer is 200 if the server reaches its database, and 503 if not. It has no limit, but it asks the database at most once in two seconds.
- The clocks of all servers have to agree within a few seconds (NTP). With more than some minutes, passkeys fail and work in the background can happen twice.
- The limits for requests (`RateLimits`) count on each server. With three servers, an address can do up to three times as much, so divide them if that is too much. The limits for wrong passwords and for finding an order by phone number count for the whole shop.
- Work in the background runs on every server and shares the work through the database. Nothing has to be chosen as the main server.
- Servers that start together prepare the database one after another. Until then, a server does not answer yet, and its log says that it waits. PgBouncer works only in the mode `session`. For a new version, stop all servers, make a backup, and start them again: an old version does not know the tables of a new one.
- With milestone 40, the web shop uses the addresses `table`, `repair`, `account` and `wishes` itself. Give an own page with one of these keys another key before the update.

**The database** stays one PostgreSQL server, because a sale, its payment and its stock are saved together. It is what limits a very large shop, so give it the best computer. A second PostgreSQL server that follows the first one (streaming replication) protects against a broken computer.

The web app consists of files that do not change, so any web server or CDN can deliver them.

## Test the backups

`ops/test-restore.sh <url>` makes a backup, restores it into a temporary database, compares every table, and deletes the temporary database. It only reads the shop, which can stay open. It runs on every change of the code; run it on your own server too, for example every month.

## Messages by email

The settings are in the [README](../README.md#messages-to-the-owner). The mail server must offer STARTTLS, usually on port 587. On port 465, the connection is encrypted from the beginning, which also works. Messages to customers use the same server. If it does not answer, they are tried again for a day. Ask your mail provider how many messages a day it allows, and set up SPF and DKIM for the domain of the sender, or many messages end up as spam. Until a message about a sensitive change has left the server, the change does not take effect, for at most 7 days.

## The owner cannot sign in any more

With another passkey, sign in and remove the lost device. Otherwise someone with access to the server gives the account a new password:

1. Stop the application.
2. Set `Owner:Password` in the local settings to the new password, the same way as at the first installation.
3. Run it once with `recover-owner`:

   ```bash
   dotnet run --project src/API/AnyShop.Api -- recover-owner
   ```

   This also removes the passkeys and the authenticator app of the owner, signs them out everywhere, and cancels every security change that is waiting.
4. Start the application, sign in with the password, and add a passkey right away. It waits 24 hours if the shop has sales.

## After a break-in

Do this in order. The first two steps take a minute.

1. **Stop.** Sign in, open the page "Security" and press "Stop everything now". If you cannot sign in, use the link in a message about a waiting change, or stop the application on the server.
2. **Cancel** the changes on the page "Security" that you did not ask for. Look at the bank account and the address for messages. You can correct them after you start again, and they then wait 24 hours.
3. **Lock your own door.** Remove passkeys and an authenticator app that are not yours. With a passkey of your own, the password alone opens nothing. If your account has only a password and somebody else may know it, they can sign in again and undo the stop: use `recover-owner`, as described above, because a new password from the page "My account" waits 24 hours. If your mailbox may be in wrong hands, change its password first: all messages go there.
4. **Find the door.** On the page "Staff", open each account and look at its devices, refunds and discounts. Close an account that somebody else used, or reset its sign-in in person.
5. **Repair prices.** The shop goes on selling, so correct a wrong price at once. "Configuration" shows every published version, with its events and rules for discounts, and can bring an older one back. Both ask for a confirmation.
6. **Look for a way back in:** roles with more permissions than before, unknown staff, keys of AI assistants and workers, tills without a connection, and carriers. If somebody signed in since, press "Sign everybody out once more".
7. **Count the damage.** Compare the refunds with the bank and the portal of the gateway, count the drawers, and look at the audit log. If the server sends a copy of it outside, compare the two.
8. **Start again** on the page "Security".

If somebody may have been on the **server or in the database** and not only in an account, stopping the shop is not enough:

1. Take the server off the network, but do not delete it. The files show what happened.
2. Set up a new server and restore a backup from before the break-in.
3. Give it new secrets: `Secrets__Key`, the password of the database, the mail account, the key for the copy of the audit log, and new keys at the gateway, the carriers and the AI provider. Everybody signs in again and needs a new password.
4. Compare the audit log of the backup with the copy outside, to see what is missing.

If personal data of customers was taken, the law can give you very little time to report it, often 72 hours. Ask somebody who knows the law of your country. This is a hint and not advice.
