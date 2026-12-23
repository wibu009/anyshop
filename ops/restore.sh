#!/bin/sh
# Restores a backup into an empty database and checks the books.
#
#   ops/restore.sh <backup file> <postgresql://... of an empty database>
#
# It never writes into a database that already has tables. Restore next to the old one, look at the result, and then
# point the shop to the new one. For an encrypted backup, GnuPG needs the private key.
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
case $file in
  *.gpg) gpg --batch --output "$work/backup.dump" --decrypt "$file"; file="$work/backup.dump" ;;
esac

pg_restore --exit-on-error --single-transaction --no-owner --dbname="$target" "$file"
psql "$target" -X --quiet --set ON_ERROR_STOP=1 --file "$here/check.sql"
echo "Restored, and the books are correct."
