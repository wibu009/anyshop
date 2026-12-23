#!/bin/sh
# Restores a backup into an empty database and checks the books.
#
#   ops/restore.sh <backup file> <postgresql://user@host:5432/name of an empty database>
#
# It never writes into a database that already has tables. Restore next to the old one, look at the result, and then
# point the shop to the new one. Everyone has to sign in again, and security changes that were waiting are cancelled:
# the owner may have stopped them after the backup was made. For an encrypted backup, GnuPG needs the private key.
set -eu
umask 077

[ $# -eq 2 ] || { echo "Usage: $0 <backup file> <url of an empty database>" >&2; exit 2; }
file=$1
target=$2
here=$(cd "$(dirname "$0")" && pwd)

if [ -f "$file.sha256" ]; then
  (cd "$(dirname "$file")" && sha256sum --check --quiet "$(basename "$file").sha256")
else
  echo "Warning: there is no checksum next to the backup." >&2
fi

tables=$(psql "$target" -XAtc "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public'")
[ "$tables" = 0 ] || { echo "The target database is not empty. Nothing was changed." >&2; exit 1; }

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
trap 'exit 1' HUP INT TERM
case $file in
  *.gpg) gpg --batch --output "$work/backup.dump" --decrypt "$file"; file="$work/backup.dump" ;;
esac

# pg_restore 17 and newer always set transaction_timeout, which older servers do not know. Zero is the default anyway, so
# the line can go. Only the lines before the first table are touched, never the data.
pg_restore --no-owner --file="$work/backup.sql" "$file"
sed '1,/^CREATE /{/^SET transaction_timeout = 0;$/d}' "$work/backup.sql" > "$work/restore.sql"
rm "$work/backup.sql"
psql "$target" -X --quiet --set ON_ERROR_STOP=1 --single-transaction --file "$work/restore.sql" > /dev/null
psql "$target" -X --quiet --set ON_ERROR_STOP=1 --file "$here/check.sql"
# The restore test compares every row, so it leaves this out.
[ -n "${RESTORE_EXACT_COPY:-}" ] || psql "$target" -X --quiet --set ON_ERROR_STOP=1 --file "$here/after-restore.sql"
echo "Restored, and the books are correct."
