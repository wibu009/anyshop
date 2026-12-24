#!/bin/sh
# Waits for wishes from the designer and starts an AI for each of them. The AI runs only when somebody asks for something,
# so waiting costs nothing.
#
#   ANYSHOP_WORKER_KEY=... ANYSHOP_URL=https://shop.example ANYSHOP_WEB=https://shop.example ops/design-worker.sh
#
# Without arguments it starts Claude Code. Any other AI works too: give its command, and it gets the task as the last argument.
set -eu
cd "$(dirname "$0")/.."
export ANYSHOP_WORKER_KEY="${ANYSHOP_WORKER_KEY:?Set ANYSHOP_WORKER_KEY}"

task='Run "ops/work.sh GET /api/work/design" and do the job it describes, for one wish. Send every request with ops/work.sh; it reads JSON from the
standard input. To look at the draft, run: node ops/look.mjs "<the address in look>" .design-worker
and then read .design-worker/computer.png and .design-worker/phone.png.'

[ $# -gt 0 ] || set -- claude --allowedTools 'Bash(ops/work.sh:*),Bash(node ops/look.mjs:*),Read(.design-worker/**)' -p

echo "Waiting for wishes. Stop with Ctrl+C."
while :; do
  # The AI takes the same wish again by itself, because it belongs to this key now.
  answer=$(echo '{}' | ops/work.sh POST /api/work/design/next) || answer=""
  case $answer in
    *'"wish":{'*)
      echo "$(date +%H:%M) A new wish."
      "$@" "$task" || echo "The AI stopped with an error. Trying again." >&2
      ;;
    *'"wish":null'*) ;;
    *) echo "The shop did not answer as expected: $answer" >&2; sleep 30 ;;
  esac
  sleep 5
done
