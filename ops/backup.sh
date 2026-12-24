#!/bin/sh
# Makes one backup of the shop's database and checks that it is readable.
#
#   DATABASE_URL              postgresql://user@host:5432/anyshop. Other people on the server can see it in the list of
#                             processes, so put the password into ~/.pgpass and not here
#   BACKUP_DIR                where the files go
#   BACKUP_KEEP_DAYS          delete older ones after a successful backup (default 30)
#   BACKUP_PUBLIC_KEY_FILE    encrypt for this GnuPG key, so the server itself cannot read its old backups
#   BACKUP_COPY_COMMAND       run with the file as its argument, to copy it out of the shop's own account.
#                             It runs once for the backup and once for its checksum
#   BACKUP_SNAPSHOT           only for the restore test: the snapshot to save
set -eu
umask 077

: "${DATABASE_URL:?Set DATABASE_URL}" "${BACKUP_DIR:?Set BACKUP_DIR}"
keep_days=${BACKUP_KEEP_DAYS:-30}
mkdir -p "$BACKUP_DIR"

name="anyshop-$(date -u +%Y%m%dT%H%M%SZ).dump"
# Left behind if the computer lost power in the middle. It would hold the whole shop without encryption.
find "$BACKUP_DIR" -maxdepth 1 -type d -name '.unfinished-*' -mmin +1440 -exec rm -rf {} +

work=$(mktemp -d "$BACKUP_DIR/.unfinished-XXXXXX")
child=
trap 'rm -rf "$work"' EXIT
# Stopping the script has to stop the dump as well, and must not leave a readable copy.
trap 'trap "" HUP INT TERM; [ -z "$child" ] || { kill "$child" 2>/dev/null; wait "$child" 2>/dev/null; }; exit 1' HUP INT TERM

pg_dump --format=custom --no-owner --exclude-table-data=temporary_notes ${BACKUP_SNAPSHOT:+--snapshot="$BACKUP_SNAPSHOT"} --file="$work/$name" "$DATABASE_URL" &
child=$!
wait "$child"
child=
pg_restore --list "$work/$name" | grep -q 'TABLE DATA public orders' || {
  echo "The backup does not contain the orders, so it was not kept." >&2
  exit 1
}

if [ -n "${BACKUP_PUBLIC_KEY_FILE:-}" ]; then
  gpg --batch --yes --trust-model always --recipient-file "$BACKUP_PUBLIC_KEY_FILE" --output "$work/$name.gpg" --encrypt "$work/$name"
  rm "$work/$name"
  name="$name.gpg"
fi

(cd "$work" && sha256sum "$name" > "$name.sha256")
# The file gets its real name last, so a file with that name is always complete.
mv "$work/$name.sha256" "$BACKUP_DIR/"
mv "$work/$name" "$BACKUP_DIR/"

if [ -n "${BACKUP_COPY_COMMAND:-}" ]; then
  for part in "$name.sha256" "$name"; do
    sh -c "$BACKUP_COPY_COMMAND \"\$1\"" copy "$BACKUP_DIR/$part"
  done
fi

find "$BACKUP_DIR" -maxdepth 1 -type f \( -name 'anyshop-[0-9]*T[0-9]*Z.dump' -o -name 'anyshop-[0-9]*T[0-9]*Z.dump.*' \) -mtime "+$keep_days" -delete
echo "$BACKUP_DIR/$name"
