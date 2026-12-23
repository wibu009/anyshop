#!/bin/sh
# Proves that backups can be restored: makes one, restores it into a temporary database, compares every table, and
# checks that a damaged file and a full database are refused. The source database is only read.
#
#   ops/test-restore.sh <postgresql://... of a running shop>
#
# The user of the URL must be allowed to create databases.
set -eu

[ $# -eq 1 ] || { echo "Usage: $0 <url of the database>" >&2; exit 2; }
source=$1
here=$(cd "$(dirname "$0")" && pwd)
base=${source%/*}
copy="anyshop_restore_test_$$"
work=$(mktemp -d)
cleanup() {
  psql "$source" -Xqc "DROP DATABASE IF EXISTS $copy" >/dev/null
  rm -rf "$work"
}
trap cleanup EXIT

fail() { echo "FAILED: $1" >&2; exit 1; }

# The exact number of rows and a fingerprint of the content of every table.
fingerprint() {
  psql "$1" -XAtc "SELECT format('SELECT %L, count(*), coalesce(sum(hashtextextended(t::text, 0)), 0) FROM %I t', table_name, table_name)
    FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE' ORDER BY table_name" > "$work/queries"
  sed 's/$/;/' "$work/queries" | psql "$1" -XAt
}

key=
if command -v gpg >/dev/null; then
  export GNUPGHOME="$work/gnupg"
  mkdir -m 700 "$GNUPGHOME"
  gpg --batch --quiet --passphrase '' --quick-generate-key restore-test default default never 2>/dev/null
  gpg --batch --quiet --armor --export restore-test > "$work/key.asc"
  key="$work/key.asc"
else
  echo "GnuPG is not installed, so encryption is not tested."
fi

file=$(DATABASE_URL=$source BACKUP_DIR="$work/backups" BACKUP_PUBLIC_KEY_FILE=$key BACKUP_COPY_COMMAND="cp -t $work" "$here/backup.sh" | tail -n 1)
[ -f "$work/$(basename "$file")" ] || fail "the backup was not copied away"

psql "$source" -Xqc "CREATE DATABASE $copy"
cp "$file" "$work/damaged.dump"
printf 'x' >> "$work/damaged.dump"
sed "s/$(basename "$file")/damaged.dump/" "$file.sha256" > "$work/damaged.dump.sha256"
if "$here/restore.sh" "$work/damaged.dump" "$base/$copy" >/dev/null 2>&1; then fail "a damaged backup was accepted"; fi

"$here/restore.sh" "$file" "$base/$copy"
fingerprint "$source" > "$work/before"
fingerprint "$base/$copy" > "$work/after"
diff "$work/before" "$work/after" || fail "the restored database differs"
if "$here/restore.sh" "$file" "$base/$copy" >/dev/null 2>&1; then fail "a database with content was overwritten"; fi

echo "Backup and restore work: $(wc -l < "$work/after") tables are identical."
