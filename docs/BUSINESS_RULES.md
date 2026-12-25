# Business rules

This is the source of truth for how selling works. If another document disagrees with it, this one wins; fix the other document. The [roadmap](ROADMAP.md) decides when each rule is built.

## 1. Money

- 1.1 A shop has one currency, chosen when it is installed. It cannot change after the first order. How amounts are written, such as `1,234 VND` or `1.234 ₫`, is a setting and never changes the amounts.
- 1.2 Amounts are decimals, rounded to the currency's smallest unit. VND has no decimal places. Halves round away from zero.
- 1.3 An order total equals the sum of its rounded lines, after discounts and with tax, plus fees. Never calculate the total a second way.
- 1.4 Prices include tax by default. A shop can decide to add the tax to the price instead. The rate belongs to the product type. Each line copies its tax rate and tax amount, and the line total always contains the tax.
- 1.5 An order-level discount is split across the lines in proportion to their price, so a partial return refunds the right amount. Each part is the difference between two rounded running totals. So the parts add up exactly, and rounding never makes a part negative or larger than its line. Returns split a line total over its pieces in the same way.
- 1.6 Discounts never make a line or an order negative.

## 2. Products

- 2.1 Orders and stock refer to variants. Every product has at least one.
- 2.2 A product type has one tracking mode: `None` for what is made when somebody orders it and for services (2.13), `Quantity`, `Serial` or `Batch`. The mode cannot change once there was stock, even if it is sold out, or once something was sold without stock. `Batch` does not exist yet.
- 2.3 Vehicles and other one-off items use `Serial`, with attributes and an optional price and note on the individual unit.
- 2.4 Quantities are decimals with a unit of measure. Whole numbers are required unless the product type allows fractions, such as goods sold by weight. Until that toggle exists, every quantity is a whole number of pieces.
- 2.5 An attribute, product type, variant or product already in use is archived, not deleted. Products of an archived type can still be received, sold and returned. A published change can never alter the kind of a value that products already have, or remove a choice they use.
- 2.6 A product has one variant for each combination of its option values, such as size and color. SKUs are unique. A barcode points to at most one active variant.
- 2.7 An event can make things cheaper for a time: one product, a kind of product or everything, by a percentage. If several fit, a product wins over its kind, and a kind over everything. The server calculates the price from the normal one at the moment of the sale, rounded as in 1.2 and never to nothing, for the web shop alone or also at the counter. The order line copies it as its price, so a later return gives back what the customer paid. A piece with a price of its own keeps that price. Discounts at the counter come on top and have their limits. A till without a connection uses the prices of its saved list.
- 2.8 A shop can make its own rules for selling: when a sale happens at a place and time, if something is true about its goods, then it gets cheaper, is refused, needs a confirmation or shows a text. Rules cannot touch stock, payments or anything after the sale. They count for the prices of 2.7. Discounts that go together are one offer, a discount that stands alone is another, and the customer gets the best one. A discount is spread over all goods that earned it, so bringing some of them back refunds what they really cost in that sale. What the customer keeps stays at its price, and what the customer takes in an exchange is a new sale with the rules of that moment. A night counts for the day on which it began. What a cashier gives comes on top, with the limit and the reason that the shop asks for; the shop's own rules need neither. The order copies what the rules did.
- 2.12 A rule can need a code. Then it only counts for an order whose customer has the code, and an order has at most one. The code can have a limit for all orders and one for each customer, who is a phone number. A cancelled order gives its use back, and a return does not. Two orders never share the last use. A code that does nothing, because the goods do not fit, another offer is better or the customer would not pay less in the end, is refused with the reason, so nobody wastes it. Whoever gets another phone number in the list of customers takes the uses at the counter along. A till without a connection does not know codes, because it cannot count their uses.
- 2.13 What is made when somebody orders it, such as a coffee, has no stock. It is never sold out, cannot be received, counted, moved or written off, and an online order holds nothing for it. If a customer brings it back, the money goes back and the stock stays as it is. Without a recipe (2.15) its cost is 0, so its whole price counts as profit.
- 2.14 A product type can offer extras: groups such as "Topping" or "Ice", from which a customer chooses for one piece, each with a price that is added. They make no variants and have no stock of their own. A group can be required and has a limit. The server adds the prices, and discounts apply to the sum. An order line copies the names and prices. The order also keeps a note of the customer for each line. For an online order, only whoever may see the contact details or works with online orders reads it, and the link from the order number and the phone number does not show it.
- 2.15 Something that is made to order can have a recipe: whole grams, milliliters or pieces of goods from the stock, for each variant and for each extra. Handing it over takes the ingredients out of the stock as a sale, at their average cost, and that is the cost of the drink. An order copies its ingredients and their cost when it is placed, so an online order takes exactly those when the customer gets it. This never stops a sale, because nobody weighs every spoon: the stock of an ingredient can become negative until somebody counts it. A drink that comes back brings no ingredients back, so its cost stays with the shop. A changed recipe counts for later sales. Ingredients can be received with the cost of all of it, such as 18,500 for 1,000 grams, because one gram costs less than the smallest coin. A product type can be only for ingredients. Nobody sells those, and the web shop never shows them.
- 2.9 A category only helps to find a product. A product is in one or in none, and there are two levels. Attributes, taxes and serial numbers belong to the product type. Removing a category keeps its products.
- 2.10 A file with products is shown completely before anything is saved: what is new, what changes, and every mistake with its line. It is imported as a whole or not at all, and only if nothing changed since the preview. A line means the product with its SKU, and in it the variant with its own SKU or with the same options. If lines contradict each other or fit several variants, that is a mistake and nobody guesses. Importing never deletes anything, and an empty cell changes nothing.
- 2.11 The stock in a file is only the first stock of new products, and arrives as a goods receipt with its cost. So importing a file twice never counts goods twice. Later, goods arrive and are counted as always.

## 3. Stock

- 3.1 On-hand stock is the sum of the movement ledger. Reserved stock is the sum of active reservations. Available is on-hand minus reserved.
- 3.2 Movements are never edited or deleted. A mistake is corrected by a new movement that refers to the original.
- 3.3 Every movement has a reason, a source document, a time and an actor.
- 3.4 Normal sales cannot make available stock negative. Only the offline sync path (see 8) and the ingredients of a recipe (2.15) may do so.
- 3.5 When an operation touches several variants, lock their stock rows in a fixed order to avoid deadlocks.
- 3.6 A stock count records the expected quantity when counting starts, then posts the difference while keeping movements made during the count.
- 3.7 A transfer between locations has two steps: sent and received. Goods in between are in transit and cannot be sold. They still belong to the shop: the average cost, the stock report and the books stay the same. Whatever does not arrive is written off as lost.
- 3.8 A serial number is unique within its variant. A unit is in one place and one state at a time: in stock, reserved, sold, damaged or lost. Between two locations, its place is "on the way". A unit that left can be received again, for example a used phone that the shop buys back, at its new cost.
- 3.10 A location is never deleted. It can close when it holds no goods, no cash shift, no open orders, no count and no till that may sell without a connection, and when nothing is on its way there. The location of the web shop cannot close.
- 3.9 Goods that get damaged or lost in the shop leave the stock with a write-off that says why.
- 3.10 An AI worker can suggest what to order again. A suggestion changes no stock and orders nothing. A person accepts or dismisses it, and the goods count when they are received.

## 4. Cost and profit

- 4.1 A goods receipt records the unit cost.
- 4.2 `Quantity` items use a moving average cost across the shop. `Serial` items use their actual cost. If stock is zero or negative before a receipt, the new average is the receipt's cost. The average is a unit cost, not an amount, so it keeps six decimal places; only amounts calculated from it are rounded.
- 4.3 An order line copies its unit cost at the time of sale. Later receipts do not change past profit. Profit is the line total without tax, minus the cost.
- 4.4 Returned goods go back into stock at the cost copied on the original line. This updates the moving average in the same way as a receipt at that cost.
- 4.5 Goods that go back to a supplier leave the stock at their cost: the average cost, or the cost of the piece. The supplier can give another amount for them. The difference is an expense or lowers one, so the profit is right.

## 5. Orders

An order has three separate statuses because payment and delivery do not happen in a fixed order.

| Status | Values |
|---|---|
| Order | `Draft`, `Confirmed`, `Completed`, `Cancelled` |
| Payment | `Unpaid`, `PartiallyPaid`, `Paid`, `PartiallyRefunded`, `Refunded` |
| Fulfillment | `Unfulfilled`, `PartiallyFulfilled`, `Fulfilled` |

- 5.1 Payment and fulfillment statuses are calculated from payments, refunds and handovers. Nobody sets them by hand.
- 5.2 An order is completed when it is fully handed over and paid. Goods with a carrier are not handed over to the customer yet, so an online order is completed when the delivery is reported. A counter sale does this in one transaction. A later return or refund does not undo it: the order stays `Completed` and `Fulfilled`, and only its payment status changes.
- 5.3 Confirming an online order reserves stock. Handing goods over consumes the reservation and writes the movement in the same transaction.
- 5.4 An unpaid prepaid order expires after a configured time and releases its reservation. Cash-on-delivery orders do not expire this way. A shop can set a time in which someone has to keep or send such an order; without that setting, they stay until a person cancels them. To keep anyone from holding all goods this way, one phone number can have at most 5 open orders, and an order has a limit per product.
- 5.5 Only an order with nothing handed over can be cancelled. After that, use a return. Any money already received must be refunded.
- 5.6 Lines copy the product name, SKU, options, price, discount, tax and cost.
- 5.7 A confirmed order is not edited in place. Changes are recorded, and totals and reservations are recalculated together.
- 5.8 An order has a technical ID and a readable number. Offline devices use their own number prefix, so numbers never collide. Numbers are unique but may have gaps.
- 5.9 Sending the same order ID with the same content returns the first result. The same ID with different content is rejected. Goods receipts, write-offs, returns, exchanges and cash movements follow the same rule with their own IDs.
- 5.10 A counter sale includes the total shown to the customer. If the server calculates a different total, for example because a price just changed, it saves nothing and the cashier confirms the new total. The server's prices always win.
- 5.11 The web shop sells the stock of one location, which the counter there shares. A sale can only take what is not reserved. Damaged goods and counts are about what is really there, so they look at everything on hand; if an order can then no longer be filled, sending it fails and a person decides.
- 5.12 A piece with a price of its own is only sold at the counter, because the web shop shows one price per variant.
- 5.13 A counter sale can wait while the next customer pays. It is only a note in that browser: it is no order, has no number and holds no stock, and its prices are the ones of the moment when it is finished.
- 5.14 A customer sees the days on which an online order should arrive, or be ready to be picked up: before ordering, and after it on the page of the order. The settings of the shop say how long it takes. An order that is paid in advance counts from the day on which all of the money is there, unless the shop promised a later day, and sending it calculates the days again. A new date replaces the old one, and the customer sees that it changed. After the last day, the order counts as late. An order that is packed for picking up is ready, and never late.
- 5.15 The customer sees every step of the goods, but not why a delivery failed, because staff write that for themselves. Somebody of the shop who brings the goods can share their position with this one customer, during the trip only. Whoever has the goods may finish the delivery, also after a move to another location, and the shop can give a failed delivery to somebody else. The shop keeps the last position for a few minutes and never a way.
- 5.16 Cash that our own people collect is owed like the cash of a carrier (6.8) until it is in a drawer. The shop sees who has it.
- 5.17 If the shop is connected to a carrier, the carrier says the delivery fee and the day before the customer orders, and the customer pays the fee that was on the screen. The server keeps it for 30 minutes. If no carrier answers or goes there, the fee and the days from the settings count. The shop pays the carrier, whose real fee can differ, for example because of the weight.
- 5.18 Asking a carrier to come changes nothing in the stock: the goods leave when the carrier says that it has them. Until then, the order cannot be cancelled or sent in another way, unless the pick-up is cancelled first, which needs the carrier's agreement. A lost answer never makes a second parcel, and only a clear "we do not know this parcel" some minutes later proves that there is none. If a carrier neither comes nor cancels, a person can free the order, and the audit log keeps who did.
- 5.19 A message of a carrier proves nothing, because carriers do not sign them. It only makes the shop ask the carrier. When the carrier says that it brought goods back, a person looks at them before they go back into stock. When it says something else than the shop, or collected another amount, the order stays in the list of work until a person has looked at it.
- 5.20 The staff can write down an order for a customer who calls or writes a message. It follows the same rules as an order from the web shop: the server prices it, the goods are reserved, and carriers, payments and refunds work the same way. The staff can also sell what is not in the web shop, even while it is closed, and give a discount within their own limit. The order keeps who wrote it down and where it came from. The limits against strangers do not count for the staff: a customer can have more open orders, a line can have more pieces, and every way to deliver and pay that works at all can be chosen. The order has no deadline to confirm, because the shop knows about it already, and as many hours to pay online as for a bank transfer, because nobody reads a message at once. The link for the customer is shown once. It also works while the web shop is closed, and then shows nothing but the order.
- 5.21 A customer who left an email address gets a message when the order is placed, paid, ready to be picked up, sent, delivered, cancelled or refunded. The owner chooses which of them go out, and in which language. A message is saved with the change that it is about and sent afterwards, so a sale never waits for the mail server. The messages of an order go out one after another, and orders from before the shop could send them get none. If nobody knows whether a message went out, it is not sent again. Nothing that a customer typed is in a message, because anybody can type the address of somebody else.
- 5.22 If the shop turns it on, a table can order several times and pay at the end. Its tab is no order: it has no number, holds no stock and takes no money. A line keeps the name, extras and price of the moment when the guest ordered it. When guests pay, a normal counter sale takes over the lines they choose, with today's tax and the discounts of that moment, and the goods leave the stock. Rules that refuse something or ask for a confirmation, such as an age, count when the table orders it, so guests can always pay for what they have. One table can pay in several sales, and no line is paid twice. Whoever takes something off a tab says why. The audit log keeps it with its price, and the owner hears about an account that does it much more than usual, as with discounts. A tab closes when nothing on it is open. If the shop turns it off, open tabs can still be paid. Goods with serial numbers cannot wait on a tab, and a till without a connection has no tabs.
- 5.23 If the shop turns it on, a page shows what has to be made: every round of a table, every counter sale and every online order that can start, until somebody marks it as made. Only things that are made to order are on it. What comes off a tab, comes back or is cancelled leaves it, and an online order that has to be paid first comes when the money is there. A sale without a connection is not on it, because the guest has everything already. The page only reads the rounds and orders, so making something changes no money and no stock. Whoever may not read the notes of online orders (2.14) only sees that there is one.
- 5.24 If the shop turns it on, a code stands on each table. Guests scan it, see the menu of that location and send what they want, without an account. Somebody who sells there accepts it, and only then it is a round on the tab of the table (5.22), at the prices that the guests saw. Before that it holds no stock, costs nothing, and nobody makes it. A rule that asks for a confirmation, such as an age, asks the person who accepts. Whoever refuses it says why, and the guests read it. The menu has everything that the web shop may show, except goods with serial numbers, and it works without a web shop. A phone sees only what it sent itself, because a picture of the code is enough to open the menu. A table can have at most 8 requests without an answer. The shop forgets every request after six hours. A code can be replaced at any time. The printed one then does nothing, and what waited for an answer with it is gone.

## 6. Payments and refunds

- 6.1 One order can have several payments and refunds. They are never edited after they succeed.
- 6.2 A gateway payment counts only after the server verifies the signature, currency and order. An order can have several tries to pay; each counts once, whether the shop hears about it from a message of the gateway or by asking. It counts for the amount the gateway confirms, which may differ from the amount due (see 6.4).
- 6.3 A bank transfer without a verified notification must be confirmed by a person with permission, and the actor is recorded. At the counter, whoever sells does it, with a permission of its own, after looking at the bank account. A transfer never counts as cash of the drawer, but the shift shows it.
- 6.4 Underpayment leaves the order partially paid. Overpayment is recorded and flagged. A payment that arrives after cancellation is recorded and queued for refund, never ignored: the order stays in the list of work until the money is paid back. The same holds for money that a gateway keeps back, for example because it suspects fraud.
- 6.5 Refunds can never exceed the amount received, including when two refunds are requested at once.
- 6.6 Gateway payments are refunded to the original source, never in cash. Only after the gateway refused a refund, that payment can go to a bank account. Cash is refunded from an open cash shift. A counter sale can also be paid back to a bank account, whatever way it was paid. Whoever recorded a transfer at the counter cannot pay it back in cash alone: somebody else does it, or a person who may confirm or approve payments. Refunds of bank transfers and cash on delivery to a bank account need approval from a second person, or a fresh passkey check when the shop has only one manager.
- 6.7 A gateway refund is pending until the gateway confirms it. A timeout means unknown: check its status before trying again. A pending refund counts for all limits, and its amount cannot be paid back in another way. If the gateway gives no clear answer for a long time, a person looks into its portal and decides. A refund to the original source needs one person with the permission to approve refunds, because the money can only go back to whoever paid.
- 6.8 With cash on delivery, the carrier owes the shop the money until it is reconciled. What the carrier has to collect is fixed when the goods leave, or when a connected carrier is asked to come, so money that arrives another way later is owed to the customer and does not hide the carrier's debt. A payout of another amount needs a reason. A failed delivery returns stock only when the goods physically arrive. What the carrier lost never returns to stock, but the customer still gets the money back.
- 6.9 Refunds have limits: each role has one for all cash refunds of one order, and the same for refunds to a bank account, and the shop can have one for all refunds of 24 hours, cash and bank transfers together, which also holds for the owner. An exchange counts only with the cash that is paid out.

## 7. Returns, exchanges and shifts

- 7.1 A return is its own document linked to the original lines. It can be partial, and the total returned can never exceed the quantity sold.
- 7.1a A customer can bring goods to any open location. They go into the stock there, and cash comes out of the drawer there. The reports of a location count a return where the goods came back, whoever sold them.
- 7.2 Returned goods are inspected: resellable goods go back to available stock; damaged goods do not.
- 7.3 A return and its refund are separate. Goods can come back before the money is sent, or the other way round.
- 7.4 An exchange is a return plus a new sale, with one amount to collect or refund. Both are saved in one transaction. The returned goods pay for the new ones as far as they go, recorded as the method `Exchange` on both orders. Only the difference moves as money, in cash or by bank transfer.
- 7.5 A `Serial` return must match a unit sold on that order. If the shop bought the unit back and sold it again, only the new order can return it.
- 7.6 Cash is handled in a shift, so without an open one, cash is neither taken nor paid out. Each cash register has at most one open shift. Expected cash is the opening float, plus cash sales and cash added, minus cash refunds and cash removed. The counted difference is recorded, not hidden. A refund or removal of more cash than expected in the drawer is refused; add cash first.
- 7.7 A closed shift does not change. A later refund belongs to the current shift.
- 7.8 A shop can limit the days in which goods can come back. The moment it ends, the end of the last business day (10.5), counted from the day of the sale, or of the delivery of an online order, is copied to the order. A person whose role allows it can make an exception, which goes to the audit log.
- 7.9 Whoever takes goods back sees first how much money the customer gets. If that is another amount by the time the return arrives, for example because a debt was paid in the meantime, nothing is taken back and the page shows the new amount.

## 8. Offline sales

- 8.1 An offline sale already happened, so the server records what the customer was actually charged, even if the price has since changed. It checks the arithmetic and flags differences for review.
- 8.2 An offline sale may make stock negative. The owner sees a conflict, and online orders that can no longer be filled wait for a decision.
- 8.3 If the same serial number was sold twice, both sales are kept and flagged. The system does not guess which is right.
- 8.4 Offline devices accept only cash or payment methods confirmed outside the app, such as a bank transfer that the seller sees in the app of the bank. Refunds need a connection. The rules of the shop (2.8) hold there too. If they changed in the meantime, the server keeps what the customer paid and says so.
- 8.5 Devices use a cached price list with a limited lifetime. A revoked device cannot sync normally; its waiting sales go to review.
- 8.6 Offline sales keep their time and the number on the receipt. If their cash shift was closed before they arrive, the shift stays as it is, and the sale says that its cash is part of the difference. Send the sales before you count the stock: if goods were counted in between, the sale says so.
- 8.7 A serial number that was sold twice leaves the stock once. If the second piece comes back, the customer gets the money, and the piece is received as new goods.

## 9. Features and configuration

- 9.1 Turning a feature off stops new use. Existing deposits, warranties, debts and points continue until they are settled.
- 9.2 Published configuration affects new orders only.
- 9.3 Approval applies to one exact draft version. Any later edit needs a new approval. Only a person can approve, publish or roll back.
- 9.4 If the published version changed after a draft was created, the draft must be updated and validated again, and approved again.
- 9.5 Points, gift cards, customer debt and supplier debt are ledgers like stock, not editable balances.

## 10. Customers, invoices and records

- 10.1 Guest order tracking needs an unguessable link, or the order number plus a contact check with rate limits.
- 10.2 When a customer's data must be deleted, remove or anonymize personal details and keep the transaction records the shop is required to keep.
- 10.3 An issued electronic invoice is never edited or deleted. Corrections go through the invoice provider and refer to the original. Check the current local rules when building the connector.
- 10.4 A failed invoice request does not undo a sale. It is retried and shown to the owner.
- 10.5 Times are stored in UTC. The shop's time zone and closing hour decide the business day. In reports, a sale counts on the day the customer got the goods, and a return on the day it came back. Net sales are without tax. The cost of goods that came back broken or got lost stays with the shop.
- 10.6 Every order, payment, refund, return, goods receipt, movement and audit entry records its actor: type (`Human`, `AiAgent`, `Integration` or `System`), ID, and the person it acted for, if any.
- 10.7 The name, phone number and address of an online order are kept apart from the order. People without the permission to see them get a masked phone number and no address, and cannot replace the address either. The label for a parcel shows all of it to whoever sends the parcel. Removing them (10.2) also removes the words of the bank next to a transfer, bank accounts, tracking codes, the notes on the lines and the reasons people typed. What a till without a connection sent is kept as it came, because it is the proof of the sale. It has to wait while the shop owes the customer money. Whoever brings an order to a customer sees the contact details of the own deliveries, as long as they are open. The door that a customer shows on the map is as personal as the address, and is removed with it.
- 10.8 A customer is somebody whom the shop knows by name and phone number, and most sales need none. A person has one entry for each phone number. The history shows what they bought at the counter, and orders of the web shop with the same number. Nobody checks a number in the web shop, so such an order only shows up there: it never makes a debt and never uses a limit.
- 10.9 A known customer can take goods and pay a part or all of it later, up to a limit of their own, if the person who sells may allow it. The debt follows from the orders, payments and goods that came back (9.5), so nobody edits it. A payment pays the oldest orders first, at any location. Goods that come back make the debt smaller before any money goes back, and goods that are not paid yet cannot be exchanged. A sale counts in the reports on the day of the goods, and its money when it arrives. A till without a connection cannot know a debt, so it only sells to somebody who pays at once. A debt does not keep a location from closing. Without the permission to see contact details, a phone number only finds somebody if it is complete, or by its last three digits.
- 10.10 Somebody who asks to be forgotten disappears from the customers, from all their orders and from the bank accounts of refunds, in one step. It has to wait while anybody still owes money or an order is open, and it needs a person who works at all locations.

## 11. Books for the accountant

- 11.1 The books show what the ledgers of the shop say, line by line, and every line leads back to its document. Nobody types a number into them. They use the business days and the days of the reports (10.5), so revenue and the cost of the goods belong to the day on which the customer got them, also if a sale without a connection arrives later.
- 11.2 The form of a country is only a suggestion. Nobody has verified it, and every page and every file says so. Rates and limits are data that a shop can change, because laws change more often than programs. A person who knows the law checks everything before it is handed in.
- 11.3 An expense is what the shop paid for other things than goods. It is never edited or deleted: another entry reverses it. Income tax and value added tax leave the bank, but they are no cost. An expense that a drawer pays takes the cash out of that drawer in the same moment, unless somebody did that before. The books of money take cash from the cash shifts.
- 11.4 A person can close the books of days that are over, never an AI. Then nobody writes expenses into them, and a correction belongs to the day on which somebody makes it. If something changes all the same, such as a late sale of a till without a connection or an expense for an earlier day, the books say what is different from the moment of closing: sums, tax rates, and what was in the drawers, in the bank and in stock at the end. Closed books can be opened again with a reason, and that stays in the history.
- 11.5 The value of goods in the books is the sum of the stock ledger at the cost of each movement (4.2). It can differ from the value in the stock report by the smallest amounts, because the average cost is rounded. It differs by more after a stock was negative, because what left it then had the old cost (4.2). Goods on the way to a customer have left the stock and are not a cost yet.
- 11.6 The cash in the books is what the drawers hold. What changed between the count of one shift and the start of the next one is a line of its own. Cash of a late sale that the count already contained is no difference (8.6), and cash that belongs to no shift has an account of its own.
- 11.7 The bank book has what AnyShop knows: transfers of customers, payouts, expenses, and money that somebody wrote down. So its balance is the one of the statement as soon as nothing is missing. What was on the account before AnyShop is the first entry.
- 11.8 Money that only goes from one account to another is neither revenue nor a cost: cash that goes to the bank or comes from it, the payout of a gateway, and money of the owner. Only the fee of the gateway is an expense. Such an entry is never edited or deleted: another one reverses it.
- 11.9 Cash moves through an open drawer, on the day on which somebody writes it down. The drawer gets the same entry, so nobody writes it twice, and it never gives more than it holds.
- 11.10 What the shop owes a supplier is a ledger: goods that arrived, minus goods that went back, minus payments. It counts only receipts for which somebody wrote down how they are paid, because nobody knows about the others. Goods are a cost when they are sold, so paying for them is none. Whoever may receive goods but not pay can only choose "later". Suppliers belong to the whole shop, so whoever may pay them sees all of it, whatever the location. Only somebody of the same location can reverse a payment from a drawer.

## Edge cases that need tests

Add each test in the milestone that builds the behavior.

1. Two sales compete for the last item: exactly one succeeds.
2. Two orders contain the same variants in opposite order: no deadlock.
3. An order is sent twice, at the same time and later: one order, one payment, one set of movements.
4. The same order ID arrives with different content: rejected.
5. Any step of a counter sale fails: nothing is saved.
6. Two refunds together exceed the amount paid: only one succeeds.
7. Three discounted items are returned one at a time: refunds add up exactly to the amount paid.
8. A price or cost changes after a sale: the order and its profit stay the same.
9. A payment arrives twice, late, too small or too large.
10. An order expires at the moment its payment arrives: the money is recorded, and the order is either kept or queued for refund.
11. An offline sale takes stock reserved by an online order.
12. A draft is edited after approval: publishing fails.
