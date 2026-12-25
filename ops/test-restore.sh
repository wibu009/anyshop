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
copy="anyshop_restore_test_$$"
# The same address with another database name. Parameters such as ?sslmode=require stay.
address=${source%%\?*}
parameters=${source#"$address"}
target="${address%/*}/$copy$parameters"
work=$(mktemp -d)
holder=
cleanup() {
  exec 3>&-
  [ -z "$holder" ] || wait "$holder" || true
  psql "$source" -Xqc "DROP DATABASE IF EXISTS $copy WITH (FORCE)" >/dev/null || echo "Remove the database $copy yourself." >&2
  rm -rf "$work"
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM

fail() { echo "FAILED: $1" >&2; exit 1; }

# The exact number of rows and a fingerprint of the content of every table. Only the notes for a few minutes are missing,
# because a backup leaves them out on purpose.
fingerprint() {
  psql "$1" -XAtqc "SELECT format('SELECT %L, count(*), coalesce(sum(hashtextextended(t::text, 0)), 0) FROM %I t', table_name, table_name)
    FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE' AND table_name <> 'temporary_notes' ORDER BY table_name" > "$work/queries"
  {
    echo 'BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;'
    [ -z "${2:-}" ] || echo "SET TRANSACTION SNAPSHOT '$2';"
    sed 's/$/;/' "$work/queries"
    echo 'COMMIT;'
  } | psql "$1" -XAtq --set ON_ERROR_STOP=1
}

# The shop may be open. One transaction stays open and shares what it sees, so the backup and the comparison look at the
# same moment.
mkfifo "$work/hold"
psql "$source" -XAtq < "$work/hold" > /dev/null &
holder=$!
exec 3> "$work/hold"
echo "BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY; SELECT pg_export_snapshot() \\g $work/snapshot" >&3
tries=0
until [ -s "$work/snapshot" ]; do
  tries=$((tries + 1))
  [ "$tries" -lt 100 ] || fail "the database did not answer"
  sleep 0.1
done
snapshot=$(cat "$work/snapshot")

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

file=$(DATABASE_URL=$source BACKUP_DIR="$work/backups" BACKUP_PUBLIC_KEY_FILE=$key BACKUP_COPY_COMMAND="cp -t $work" BACKUP_SNAPSHOT=$snapshot "$here/backup.sh" | tail -n 1)
[ -f "$work/$(basename "$file")" ] && [ -f "$work/$(basename "$file").sha256" ] || fail "the backup was not copied away"

psql "$source" -Xqc "CREATE DATABASE $copy"
cp "$file" "$work/damaged.dump"
printf 'x' >> "$work/damaged.dump"
sed "s/$(basename "$file")/damaged.dump/" "$file.sha256" > "$work/damaged.dump.sha256"
if "$here/restore.sh" "$work/damaged.dump" "$target" >/dev/null 2>&1; then fail "a damaged backup was accepted"; fi

RESTORE_EXACT_COPY=1 "$here/restore.sh" "$file" "$target"
fingerprint "$source" "$snapshot" > "$work/before"
fingerprint "$target" > "$work/after"
diff "$work/before" "$work/after" || fail "the restored database differs"
if "$here/restore.sh" "$file" "$target" >/dev/null 2>&1; then fail "a database with content was overwritten"; fi

[ "$(psql "$target" -XAtc "SELECT count(*) FROM temporary_notes")" = 0 ] || fail "the backup has notes that should only live for minutes"

# What a real restore does on top: nobody stays signed in, and no old security change comes back.
psql "$target" -Xq --set ON_ERROR_STOP=1 --file "$here/after-restore.sql"
[ "$(psql "$target" -XAtc "SELECT count(*) FROM pending_changes WHERE status = 'Waiting'")" = 0 ] || fail "a security change is still waiting"

echo "Backup and restore work: $(wc -l < "$work/after") tables are identical."
