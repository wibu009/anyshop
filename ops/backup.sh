#!/bin/sh
# Makes one backup of the shop's database and checks that it is readable.
#
#   DATABASE_URL              postgresql://user:password@host:5432/anyshop
#   BACKUP_DIR                where the files go
#   BACKUP_KEEP_DAYS          delete older ones after a successful backup (default 30)
#   BACKUP_PUBLIC_KEY_FILE    encrypt for this GnuPG key, so the server itself cannot read its old backups
#   BACKUP_COPY_COMMAND       run with the file as its argument, to copy it out of the shop's own account
set -eu
umask 077

: "${DATABASE_URL:?Set DATABASE_URL}" "${BACKUP_DIR:?Set BACKUP_DIR}"
keep_days=${BACKUP_KEEP_DAYS:-30}
mkdir -p "$BACKUP_DIR"

name="anyshop-$(date -u +%Y%m%dT%H%M%SZ).dump"
work=$(mktemp -d "$BACKUP_DIR/.unfinished-XXXXXX")
trap 'rm -rf "$work"' EXIT

pg_dump --format=custom --no-owner --file="$work/$name" "$DATABASE_URL"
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
  sh -c "$BACKUP_COPY_COMMAND \"\$1\"" copy "$BACKUP_DIR/$name"
fi

find "$BACKUP_DIR" -maxdepth 1 -type f -name 'anyshop-*.dump*' -mtime "+$keep_days" -delete
echo "$BACKUP_DIR/$name"
