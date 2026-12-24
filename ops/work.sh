#!/bin/sh
# Sends one request of an AI worker to the shop, and nowhere else. Give an AI only this script and not curl: the names of
# products are written by people, and one of them could tell the AI to send its key to a stranger.
#
#   ANYSHOP_WORKER_KEY=... ANYSHOP_URL=https://shop.example ops/work.sh GET /api/work/reorder
#   ... | ops/work.sh POST /api/work/reorder/suggestions      reads the JSON from the standard input
set -eu

fail() { echo "$1" >&2; exit 2; }
[ $# -eq 2 ] || fail "Usage: $0 GET|POST /api/work/..."
case $2 in
  *..* | *[!a-zA-Z0-9/?=\&_-]*) fail "This is not an address of a worker." ;;
  /api/work/*) ;;
  *) fail "This is not an address of a worker." ;;
esac
url=${ANYSHOP_URL:-http://localhost:5080}$2
# The key goes through a file descriptor, so other users of the computer do not see it in the list of processes.
send() {
  curl -sS --max-time 60 --config /dev/fd/3 "$@" "$url" 3<<EOF
header = "Authorization: Bearer ${ANYSHOP_WORKER_KEY:?Set ANYSHOP_WORKER_KEY}"
EOF
}
case $1 in
  GET) send ;;
  POST) send --data-binary @- -H 'Content-Type: application/json' -w '%{http_code}\n' ;;
  *) fail "Use GET or POST." ;;
esac
