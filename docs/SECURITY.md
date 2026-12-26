# Security

The design assumes that some account will eventually be stolen. The goal is to make the damage small, visible and recoverable.

These controls protect against stolen accounts. They do not protect a shop whose server or database host is fully compromised.

## How people sign in

- A **passkey** is the normal way in. It proves the person and the device, and does not work on a fake page. Once an account has one, its password alone is not enough.
- For a device without passkeys there is an **authenticator app**: a code of 6 digits after the password. A fake page can ask for such a code, so a passkey stays the better way. If an account has both, the app opens it, but only the passkey confirms a sensitive change. Each code counts once. Wrong codes count like wrong passwords, but the password then stops working for twice as long every time, up to a day, until the right person signs in. The owner hears that somebody knows the password.
- Setting up the app also makes 10 **recovery codes** for a lost phone. Each works once, and the person gets a message about it. The key of the app and these codes are shown once, to the person who sets it up. The server keeps the key encrypted, because it needs it for every code, and only hashes of the recovery codes.
- The owner can demand a second step for a **role**. Whoever has the role and no second step can do nothing else until they add one, except for what everybody with an account can read, such as the names of products. There are no codes by SMS or email: a phone number can be taken over, and whoever has the mailbox has both.
- A new password must not be one of the 30,000 most common words and passwords, also not with numbers around it, and must not contain the name or the address of the account. This also holds for the owner's password in the settings of the server.
- Everybody sees where their account is **signed in** and can end each session. The account gets a message about a sign-in on a new device. A session ends after at most 12 hours without a click, also if the page stays open, and after 30 days in any case. The server keeps the network address of a session for 180 days after its last use. The kind of browser also stays in messages and in the audit log.
- After 10 wrong passwords in a row, the password of that account stops working for 15 minutes, and the owner gets a message. Passkeys and open sessions go on working. An owner with only a password can be kept from signing in this way, which is one more reason to add a passkey.
- The keys that protect the session cookies are in the database, encrypted with `Secrets:Key`. With another `Secrets:Key`, everybody signs in again.
- Access is loaded again for every request. Closing an account, changing a role or ending the sessions counts from the next click.
- A **confirmation** is a new passkey check, or while an account has no passkey, the password with a code if there is an authenticator app. Signing in with a passkey or a code counts as one. It lasts 5 minutes. Without it, an open session cannot change staff, roles, sign-in, keys of AI assistants and AI workers, or security settings. Closing an account is the one exception, because it has to be quick.

## Stolen admin account

The most valuable target is where the money goes.

- Changing a payout account, gateway key or refund limit requires a fresh passkey check, waits 24 hours, and notifies the owner through a separate channel with a cancel link.
- Adding another payout account or gateway counts as a change. During first setup, before the shop opens, there is no delay. Turning a gateway off is always immediate.
- Changing the owner's sign-in or notification channel has the same delay, and the old channel is notified. So has a new authenticator app, because it would lock out the real owner. Removing a lost device works at once, except for the last passkey, and for the app if there is no passkey.
- The 24 hours count from the moment the message left the server. If no message can be sent, the change waits for up to 7 days.
- The shop counts as open after its first sale. A stricter limit never waits.
- Cancelling a waiting change also signs out the account that asked for it. The link in the message works without signing in.
- All cash refunds together have an optional limit in 24 hours, which also holds for the owner.
- Saved secrets can be replaced or removed but never viewed. The one exception is a new access key for an AI assistant or an AI worker: AnyShop makes it, shows it once, and keeps only a hash. The authenticator app of a person is another, as described above.
- Admins cannot permanently delete orders, payments or audit records through the application.
- There is no export of all customers. Whoever may see contacts reads them one page at a time.

## If somebody broke in

- The owner can **stop the shop** on the page "Security", with one button and without a confirmation, because every minute counts. Everybody else is signed out, and so are the other browsers of the owner. Nobody gets money out, changes prices or settings, gives more credit, downloads the books or lets somebody in, and that includes the owner. No AI gets in, changes that were waiting do not take effect, and refunds that somebody approved do not go to the gateway. Selling goes on, so staff sign in again.
- Only the owner in person can still correct a price or bring back an older version of the configuration, after a confirmation. Otherwise a shop that goes on selling would sell at the prices of the thief.
- Closing accounts, resetting a sign-in, changing roles, and removing keys, tills, carriers and the account for invoices still work, because the owner needs them to repair things.
- What the stop does **not** end: discounts by hand up to the limit of a role, customers who buy on credit within their old limit, writing off goods and sending them away, writing down what tables order, selling gift cards and paying with them, writing invoices for sales, and using points of customers. Nobody pays a card out or gives it a new code. Nobody takes anything off a tab, because that hides cash. They leave the shop with a record and a name. A request that was already running in that second can still finish.
- Starting again asks for the passkey, or for the password and a code. All changes that still wait then get the whole 24 hours once more. For an owner with **only a password**, a thief who knows it can sign in again and start everything. That is the best reason for a passkey. A new password of the owner waits 24 hours as always, so in this case use `recover-owner` on the server.
- The page of an **account** shows what it sold, gave away, paid back and took out of a drawer in the last days, on which devices it was signed in, and its entries in the audit log.
- The owner gets a message if one account gives away much more than fits the shop: in 24 hours, more than an average day's sales, or more than a fifth of them in at least three steps. It counts refunds and discounts by hand, once a day for each account. It needs a week of sales to know what is usual. It does not see somebody who takes small amounts for a long time, or sales of a till without a connection that arrive more than a day later.
- The steps to follow are in [OPERATIONS.md](OPERATIONS.md#after-a-break-in).

## Stolen staff account

- Staff see only their assigned locations and tasks. The owner defines the roles. Costs and profit are a permission of their own. The audit log is not split by location, so its permission covers the whole shop.
- Codes for discounts are no secrets: everybody who prepares the configuration reads them, and customers pass them on. Protect the shop with a limit and a last day. One visitor can try 20 codes in ten minutes, in the cart and with orders. An order with a code that everybody can use only once says whether a phone number used it already, so another phone number is another try.
- Discounts, voids and refunds have limits. Larger ones need a manager.
- Taking cash out of a drawer for another reason, such as the bank, has no limit. It is recorded with a reason, in the shift and in the audit log.
- Customer phone numbers are masked for everyone without the permission to see them, and bulk export is not available.
- When the staff write down an order, the browser keeps what they typed until the server answers, so nothing is recorded twice. It stays in that tab and is gone when the tab closes, somebody signs out or another person signs in. The link for the customer only stays in memory.
- Confirming a bank transfer, taking one at the counter and approving a refund to a bank account are permissions of their own.

## Stolen customer account

A customer can have an account in the web shop (rule 10.12). It is apart from the staff: another table, another cookie, and no permission at all. There is no password that somebody could steal or use twice. A code of six digits goes to the email address, and whoever reads those messages is the owner of the account.

- The server keeps the code encrypted, because six digits are easy to find out from a hash, and of the secret in the cookie only a hash. A new sign-in always makes a new secret, and signing out ends it on the server. Scripts cannot read the cookie, and other sites cannot send it.
- A code works once and for ten minutes. After five wrong ones from a network, or 30 from everywhere, the address waits ten minutes. An address gets at most five codes in an hour, and a network asks for at most 20.
- The answer is the same whether an address has an account or not.
- A thief who reads the mailbox sees orders, addresses and points, and can cancel an order until it is paid or sent. They cannot pay with anything, because the shop keeps no card. Points only work at the counter.
- An account becomes one with a customer of the counter only with a code that the customer shows there. A phone number is not enough, because it is on every parcel.
- Only somebody who manages customers connects an account with a customer. Whoever only sells could give the prices and the history of a reseller to their own account.
- On a shared computer, signing out also forgets the orders of the account, an order that is still on its way, and the address in the browser. Somebody who lost a device can sign out everywhere.

Without an account, an order is opened by a link with a random secret, of which the server keeps only a hash. If the customer left an email address, the secret also waits encrypted until the first message has left, and it is in that message. A customer who mistypes the address sends the link to somebody else, who can then see the order with a masked phone number, and cancel it until it is paid or sent. The secret is in the part of the address that browsers do not send, so it is not in any server log. The link of a repair (rule 7.12) works in the same way. Its page shows neither a name nor a phone number, and whoever has it can say yes or no to the price.

- Card numbers are never stored or handled by AnyShop.
- Changing an email address or spending points requires confirmation.
- A customer can read only their own orders. Test this on every endpoint.

## Payments

- A gateway payment counts only after the server verifies the signature, amount, currency and order reference. Manually confirmed transfers record who confirmed them.
- A repeated gateway notification is counted once.
- A browser redirect is never proof of payment.
- Gateway refunds go only to the original payment source. Cash and bank transfers follow rule 6.6 in [BUSINESS_RULES.md](BUSINESS_RULES.md). All refunds have a daily limit.
- Custom connectors run as separate services with no database access. The server calls only approved hosts, never private network addresses. The addresses of a gateway are in the configuration of the server, not in a form, and redirects are not followed.
- The keys of a gateway are encrypted with AES-256 in GCM mode. The key for that is only on the server (`Secrets:Key`), so a stolen database or backup does not open them. Nothing returns them, not even in part.
- What the gateway gets about an order is its number, the amount and the address of the customer's browser. It never sees the secret of the order's link.
- The simulator takes any payment, so the application refuses to start with it outside Development.

## Following a delivery

- The map is behind the secret link from ordering. Nobody else can ask for it, and the secret is never a part of an address on the server. The link that somebody gets for an order number and a phone number shows the steps and the days, but neither the door nor the position: both numbers are on the label of a parcel.
- Only the person who brings an order can share a position for it, and only between starting the trip and ending it. There is one position for each delivery, for three minutes, and no history. So nobody can find out later where a member of staff was.
- Pictures of a map come from another server, which learns the address of the visitor and the part of the map. They only load when somebody opens a map or follows a trip. Another server for them is a setting.
- "Show me the way" on the page of whoever delivers opens Google Maps with the door or the address of the customer. Whoever does not touch it sends nothing to Google.
- The key of a carrier is encrypted, only the owner enters it after a confirmation, and nobody sees it again. The server only calls the addresses of the carriers in its own configuration. A carrier gets the name, the phone number and the address of the customer, what is in the parcel and what it is worth, and only when somebody asks it to come. While a customer looks at the fee, it gets the ward, the weight and the value. One visitor can only ask for the fee of 120 addresses in ten minutes, and the server keeps a hash of the visitor's address that long.
- GHN and GHTK do not sign their messages. So a message only makes the shop ask the carrier with its own key, and whoever forges one only causes a question. The answer is always the same, so nobody learns which codes exist.
- The keys of a marketplace app and its tokens are encrypted like those of carriers, never returned, and in no log. The tokens change every few hours. The page on which the owner agrees sends a code back in the address. It works once, only the owner can use it, only for the connection that they started, and the browser removes it from the address at once.
- A marketplace decides about its own orders: their prices, and whether they are sent, cancelled or done. Whoever takes over that account can make orders and hold goods, but gets no money and sees nothing of this shop. The owner can disconnect it at any time, also in an emergency.
- The password for the electronic invoices is encrypted, only the owner enters it after a confirmation, and nobody sees it again. The server only calls the address in its own configuration. The provider gets what was sold and the details of the buyer.
- The simulator of the carriers is refused outside Development, because nobody would ever come for a parcel.
- Messages of all other carriers are signed with a secret that is encrypted and never shown again, and an old message does not count. A carrier only changes shipments that have its own name.

## Tills without a connection

- Only the owner allows a till, after a confirmation. Its sales are the only ones whose prices the server believes, so allow only computers of the shop.
- The browser saves the prices, the serial numbers in stock, the open cash shifts, and the name, email address, role and permissions of the person who was signed in. It saves no costs and no customers. Signing out removes them, but not the sales that are not sent yet. The prices stop working after the time in the setting "Hours to sell without a connection".
- Without a connection, nobody can check a password. Whoever opens the browser of a till can sell on it, so lock the computer.
- Every price, tax, discount, total and piece that does not fit is shown to people with the permission for it. The server cannot check who sold something, when, or whether the sale happened at all. So nobody gets money back for a sale that somebody still has to look at, unless they may review offline sales themselves. Give this permission to people who do not work at a till. The owner blocks a lost till, and what it sends after that stays out of the books until a person decides.

## AI workers and bots

The page "AI" shows everything by job: AI workers in the server, AI workers on a computer of the owner, and AI assistants.

A valid key proves which account is calling, not that the caller is really an AI. A thief with the key looks the same, so identity is only the first of three layers.

- **Identity:** each AI worker has its own account, one job, one responsible person and short-lived keys. It never uses a person's account. A key is valid for at most 14 days.
- **Access:** it can read and change only what its job needs. Its key opens the addresses of its job and nothing else, and no person or other AI can use them. Refunds, price changes and cancellations are suggestions for a person to approve.
- **Limits:** each job has limits on speed, records read and records changed. Exceeding them locks the worker and notifies the owner, even with a valid key. The answer that would go over a limit is not given out. A day is 20 hours here, so work that starts every night at about the same time never counts twice. Around the start of an hour or a day, up to twice the limit is possible. Time does not unlock a worker; the owner gives it a new key, and the old one stays worthless.

A **link to a draft** shows the web shop with that draft to everybody who has it, for two hours, and opens nothing else. It is encrypted with the key of the server (`Secrets:Key`), so nobody can make one. The token is behind the `#`, so no server writes it into a log. The link ends early when the draft is published or discarded.

An AI can **add pictures from the web**. The server loads them only over HTTPS and only from public addresses. It checks the address of the connection itself, also after a redirect, so no name can lead it into the network of the shop. It takes nothing but JPEG, PNG, WebP and GIF up to 1 MB. It uses no proxy, because the check would not hold there.

The design worker reads wishes from people who may prepare drafts, and changes only the look, the pages and the events of the draft that a wish belongs to. An event can lower prices, so the person who publishes reads them first. It adds pictures only while it works on a wish. No AI adds more than 50 in a day or brings back a picture that a person took away. A wish that workers began a few times and never finished ends, because every try costs money. The words of a wish lead the AI, so the computer of a worker outside should hold nothing that people who prepare designs must not see.

An **AI employee** in the server uses a key of the owner at an AI provider. The key is encrypted like those of payment gateways and never shown again. It goes only to the provider it was entered for: another address needs a new key. An address that the owner types in must be public. Only the settings of the server (`Ai:LocalAddress`) can point to an AI in its own network. Every one has the account of a worker without a usable key, and works through the same commands, limits and locks as a worker outside. The provider gets the wish, the design, the kinds of products and the descriptions of pictures, and nothing about customers, orders, costs or stock. What it answers to a refused request is not shown or logged, because it can repeat the key. This AI opens only addresses that the person wrote in this wish, so no text in a design makes it send something away. A run ends within seconds when somebody cancels the wish, closes the draft, removes the key or gives the AI a break. If only the AI went away, another one can go on with the wish. Calling an AI back needs a confirmation, because from then on it costs money again.

AIs work for the shop only. Their instructions tell them to decline everything else at once, but an AI can be talked into forgetting that. So the limits are also in the server: an AI has only the tools of its job, none of them runs a program, an answer has at most 600 characters, one wish writes at most 30,000 characters into a draft, and texts in a design are plain text. So people who may prepare drafts can still trick an AI into writing something else, but not much of it, and the limits for a wish and for a day hold.

Every request above 1 MB is refused before it is read, except a file with products from somebody who is signed in, which can have 4 MB. Such a file comes from outside, so its unpacked size, rows and columns have limits, and nothing in it can make the server open another file or address. A text in an export stays a text, so no spreadsheet calculates it. A draft can have at most 100 changes and 200,000 characters.

Requests without an account are counted per address. Each of these has its own limit in a minute: reading, pictures, orders, signing in, and looking up an order by its number and phone. A browser on a shared address shares its limit. Behind a reverse proxy, the server must know that proxy (`Shop:TrustedProxies`). Without that setting, it believes nobody who claims to pass on another address, so all visitors look like one. The web server asks what a page is about before it sends it, and passes on for whom (`X-Page-Visitor`). The application believes that only from its own computer. Over this limit, pages open without a title from the server.

A web shop order needs no proof that the phone number is real. So a visitor with invented numbers can order many goods with payment on delivery, and hold them as long as nobody cancels. A shop where that happens sets "Hours to confirm" on the page "Shop settings": such an order then ends by itself unless a person keeps or sends it. The shop should also call before it sends something expensive.

Looking up an order needs its number and phone number, at most 10 times an hour for one phone number. It gives a link that can look but not cancel, and that shows no map.

Points of customers are worth money too. Whoever sells can use the points of any customer that they find, because the customer stands at the counter. Every use has the order and the name of the seller, the customer sees it on the receipt, and the owner hears about an account that uses or gives much more than usual.

The code of a gift card is worth its money, so it is a secret. It has 80 random bits, so nobody finds one by trying. The browser makes it, the shop keeps only its hash, and no page and no log shows it again. Giving a lost card a new code would let somebody spend it, so it needs the permission to confirm payments, stops in an emergency, and is in the audit log.

The code on a table of a café is no secret, because every guest can take a picture of it. It opens the menu and sends a request, and nothing more: a person at the counter accepts each one, a table can have only a few without an answer, and a phone never sees what others at the table ordered. The owner ends a code that somebody misuses. Guests share the address of the Wi-Fi, so their limit is higher than the one for orders of the web shop.

Outside bots that prove their identity may read public products within limits. Unknown clients get stricter limits. Public prices can still be copied slowly; customer data, orders and costs are never public.

## What browsers allow

- `ops/Caddyfile` is a ready web server with HTTPS. Its headers let a page load programs only from the shop itself, frames only from YouTube and Vimeo, and nobody else can put the shop into a frame. So a text that somebody smuggled into a page cannot run, and a fake page cannot hide the real one under its buttons. The browser checks run with the same headers.
- Pictures may come from any address with HTTPS, because the shop can choose the server for its maps. Styles inside of pages are allowed, because labels and the designer need them.
- Answers of the API are never stored by browsers, except pictures and the list of wards.
- Dependabot looks for packages with known problems. The build fails if the server uses one with a serious problem, and a check on GitHub fails if a page does. Code scanning looks at every change. The settings of the repository decide about two more: security fixes by themselves, and refusing commits with secrets that GitHub knows.

## Pages and plugins

- The page builder uses registered blocks. It does not accept raw scripts, and links only to `https`, `mailto`, `tel` and pages of the shop.
- Uploaded pictures are recognized by their content, and are sent with a header that keeps browsers from reading them as anything else. The owner can delete one for good; browsers may still show it for a day. All pictures together have a limit, which the shop can change.
- Checkout and sign-in pages cannot load custom code.
- Custom blocks from outside the trusted code base run in a sandboxed frame.

## Audit and recovery

- Deleting a customer's personal data keeps the anonymized transaction records.
- Sensitive actions record who, what, when, and the values before and after, without secrets.
- An entry is saved in the same transaction as the change it describes.
- The audit log is append-only. The server can send a copy to storage outside, which nobody with an account in the shop can change or turn off. The owner gets a message if nothing arrives there for an hour.
- Backups are stored outside the shop's own account, and can be encrypted so that the server cannot read them. Restoring one is tested on every change; see [OPERATIONS.md](OPERATIONS.md).

## Reporting a problem

Do not put real secrets or customer data in a public issue.
