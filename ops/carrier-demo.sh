#!/bin/sh
# Plays a carrier: signs one message and sends it to the shop, so you can see what customers see before a real carrier is
# connected. docs/OPERATIONS.md explains the format.
#
#   CARRIER_URL=http://localhost:5080/api/carriers/<id>/notify CARRIER_SECRET=... ops/carrier-demo.sh <tracking code> <step> [place]
#
# Steps: AtPlace, OutForDelivery, Delayed, Delivered, Failed, TryAgain
set -eu

fail() { echo "$1" >&2; exit 2; }
[ $# -ge 2 ] || fail "Usage: $0 <tracking code> <step> [place]"
: "${CARRIER_URL:?Copy the address from the page Carriers}" "${CARRIER_SECRET:?The secret that you entered there}"
for text in "$@"; do
  case $text in *[\"\\]*) fail "No quotes or backslashes, please." ;; esac
done
time=$(date +%s)
id=$(cat /proc/sys/kernel/random/uuid 2>/dev/null || uuidgen)
place=${3:+",\"place\":\"$3\""}
body="{\"id\":\"$id\",\"trackingCode\":\"$1\",\"step\":\"$2\"${place:-}}"
# The secret goes through the environment, so other users of the computer do not see it in the list of processes.
signature=$(printf '%s.%s' "$time" "$body" | SECRET=$CARRIER_SECRET python3 -c 'import hashlib, hmac, os, sys; print(hmac.new(os.environ["SECRET"].encode(), sys.stdin.buffer.read(), hashlib.sha256).hexdigest())')
curl -sS --max-time 30 -w '%{http_code}\n' -H 'Content-Type: application/json' -H "X-AnyShop-Time: $time" -H "X-AnyShop-Signature: $signature" --data-binary "$body" "$CARRIER_URL"
