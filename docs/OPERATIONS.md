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

## Restore

1. Stop the application, so nobody sells into the old database.
2. Create an empty database and restore into it. The script refuses a damaged file and a database that has content:

   ```bash
   ops/restore.sh /var/backups/anyshop/<file> 'postgresql://anyshop@localhost:5432/anyshop_restored'
   ```

3. The script checks the books: stock against the ledger, orders against their lines, refunds against payments. `ops/check.sql` does the same for any database and changes nothing.
4. Point `ConnectionStrings__AnyShop` to the new database and start the application.
5. Everyone has to sign in again, and security changes that were waiting are cancelled. Look at the pages "Staff", "Roles" and "My account" at once: accounts that were closed and passkeys that were removed after the backup are back.
6. Sales after the backup are missing, so compare the cash.

## Test the backups

`ops/test-restore.sh <url>` makes a backup, restores it into a temporary database, compares every table, and deletes the temporary database. It only reads the shop, which can stay open. It runs on every change of the code; run it on your own server too, for example every month.

## Messages by email

The settings are in the [README](../README.md#messages-to-the-owner). The mail server must offer STARTTLS, usually on port 587. Port 465 is refused at the start, because it needs another kind of connection. Until a message about a sensitive change has left the server, the change does not take effect, for at most 7 days.

## The owner cannot sign in any more

With another passkey, sign in and remove the lost device. Otherwise someone with access to the server gives the account a new password:

1. Stop the application.
2. Set `Owner:Password` in the local settings to the new password, the same way as at the first installation.
3. Run it once with `recover-owner`:

   ```bash
   dotnet run --project src/API/AnyShop.Api -- recover-owner
   ```

   This also removes the passkeys of the owner, signs them out everywhere, and cancels every security change that is waiting.
4. Start the application, sign in with the password, and add a passkey right away. It waits 24 hours if the shop has sales.
