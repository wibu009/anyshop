# Operations

What the person who runs the server has to do. The scripts are in `ops/` and need `psql`, `pg_dump` and `pg_restore` of the same or a newer version than the database server.

## Back up

```bash
DATABASE_URL='postgresql://anyshop:<password>@localhost:5432/anyshop' BACKUP_DIR=/var/backups/anyshop ops/backup.sh
```

Run it every day, for example with cron, and look at the result. It writes a dump and a checksum, checks that the dump is readable, and deletes files that are older than 30 days.

- **Keep a copy somewhere else.** Set `BACKUP_COPY_COMMAND` to a command that uploads the file to storage which the shop's own account cannot delete from. A backup on the same server does not survive a break-in or a broken disk.
- **Encrypt it.** A backup contains orders, email addresses and password hashes. Create a GnuPG key on your own computer, copy only the public half to the server, and set `BACKUP_PUBLIC_KEY_FILE` to it. Then nobody on the server can read the backups. Keep the private key safe: without it, you cannot read them either.

## Restore

1. Stop the application, so nobody sells into the old database.
2. Create an empty database and restore into it. The script refuses a damaged file and a database that has content:

   ```bash
   ops/restore.sh /var/backups/anyshop/<file> 'postgresql://anyshop:<password>@localhost:5432/anyshop_restored'
   ```

3. The script checks the books: stock against the ledger, orders against their lines, refunds against payments. `ops/check.sql` does the same for any database and changes nothing.
4. Point `ConnectionStrings__AnyShop` to the new database and start the application.
5. Look at the page "Security" at once. A change that was waiting when the backup was made takes effect if its time is over. Sales after the backup are missing, so compare the cash.

## Test the backups

`ops/test-restore.sh <url>` makes a backup, restores it into a temporary database, compares every table, and deletes the temporary database. It only reads the shop. It runs on every change of the code; run it on your own server too, for example every month.

## The owner lost every device

Sign in with another passkey if there is one, and remove the lost device. Otherwise run `ops/remove-owner-passkeys.sql` on the database server. Then the password works again, and all sessions end. Add a new passkey right afterwards; it waits 24 hours if the shop has sales.

There is no way yet to set a new password for an owner who forgot it and also lost every device.
