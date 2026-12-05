#!/usr/bin/env bash
# Extract a reviewer's structured verdict from its CLI output.
#
# Usage: scripts/review-extract.sh <reviewer CLI output> <dest.json>
#
# Accepts the envelopes the reviewer CLIs produce: claude's .structured_output,
# a bare verdict object, or a JSON string in .result (claude) or .response (agy).
#
# Exit codes:
#   0  <dest.json> holds one object with a .verdict
#   1  no parseable verdict (empty answer, prose only, or invalid JSON)
set -euo pipefail

[ $# -eq 2 ] || { echo "usage: $0 <raw> <dest>" >&2; exit 64; }
src="$1" dest="$2"

if [ ! -s "$src" ]; then
    exit 1
fi

# Extract structured output across CLI envelope formats (.structured_output,
# root object, .result JSON string, or .response JSON string).
if jq -e '
    if type == "object" and (.structured_output | type == "object") and (.structured_output.verdict? != null) then
        .structured_output
    elif type == "object" and (.verdict? != null) then
        .
    elif type == "object" and (.result? | type == "string") then
        (.result | fromjson? // empty)
    elif type == "object" and (.response? | type == "string") then
        (.response | fromjson? // empty)
    else
        empty
    end
    | select(type == "object" and (.verdict? != null))
' "$src" > "$dest" 2>/dev/null && [ -s "$dest" ]; then
    exit 0
fi

# agy can put prose before the JSON in .response, or repeat the object
# (seen in 164's live probes: "Running `grep` ...\n{...}\n{...}"); a
# single fromjson rejects both. Take the last verdict object in the text.
text="$(jq -r 'if type == "object" then (.result? // .response? // empty) else empty end
    | select(type == "string")' "$src" 2>/dev/null)" || exit 1
[ -n "$text" ] || exit 1
{ printf '%s\n' "$text" | sed -n '/^[[:space:]]*{/,$p' \
    | jq -cs 'map(select(type == "object" and .verdict? != null)) | last // empty' 2>/dev/null \
  || printf '%s\n' "$text" | jq -cR 'fromjson? | select(type == "object" and .verdict? != null)' 2>/dev/null \
    | tail -1; } > "$dest"
[ -s "$dest" ]
