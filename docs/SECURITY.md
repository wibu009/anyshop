# Security

The design assumes that some account will eventually be stolen. The goal is to make the damage small, visible and recoverable.

These controls protect against stolen accounts. They do not protect a shop whose server or database host is fully compromised.

## Stolen admin account

The most valuable target is where the money goes.

- Changing a payout account, gateway key or refund limit requires a fresh passkey check, waits 24 hours, and notifies the owner through a separate channel with a cancel link.
- Changing the owner's sign-in or notification channel has the same delay, and the old channel is notified.
- Saved secrets can be replaced or removed but never viewed.
- Admins cannot permanently delete orders, payments or audit records through the application.
- Bulk customer exports require a fresh passkey check and notify the owner.

## Stolen staff account

- Staff see only their assigned locations and tasks.
- Discounts, voids and refunds have limits. Larger ones need a manager.
- Customer phone numbers are masked, and bulk export is not available.

## Stolen customer account

- Card numbers are never stored or handled by AnyShop.
- Changing an email address or spending points requires confirmation.
- A customer can read only their own orders. Test this on every endpoint.

## Payments

- An order is paid only after the server verifies the gateway's signature, amount, currency and order reference.
- A repeated gateway notification is counted once.
- A browser redirect is never proof of payment.
- Refunds go only to the original payment source and have a daily limit.
- Custom connectors run as separate services with no database access. The server calls only approved hosts, never private network addresses.

## Pages and plugins

- The page builder uses registered blocks. It does not accept raw scripts.
- Checkout and sign-in pages cannot load custom code.
- Custom blocks from outside the trusted code base run in a sandboxed frame.

## Audit and recovery

- Sensitive actions record who, what, when, and the values before and after, without secrets.
- The audit log is append-only and can be sent to storage the shop admin cannot change.
- Backups are stored outside the shop's own account. Restoring one must be tested.

## Reporting a problem

Do not put real secrets or customer data in a public issue.
