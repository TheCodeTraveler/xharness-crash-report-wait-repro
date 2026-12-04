#!/usr/bin/env bash
# One-command local repro: ./scripts/repro.sh  (needs git, python3, internet; any OS with bash)
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
work="${WORK_DIR:-$root/work}"
rm -rf "$work"; mkdir -p "$work"
"$root/scripts/checkout-xharness.sh" "$work/xharness-unpatched"
"$root/scripts/run-xunit.sh" "$work/xharness-unpatched" "$work/results-unpatched"
"$root/scripts/checkout-xharness.sh" "$work/xharness-patched"
"$root/scripts/run-xunit.sh" "$work/xharness-patched" "$work/results-patched" "$root/patches/wait-for-matching-report.patch"
rc=0
python3 "$root/scripts/assert-leg.py" bug "$work/results-unpatched" || rc=1
python3 "$root/scripts/assert-leg.py" control "$work/results-unpatched" || rc=1
python3 "$root/scripts/assert-leg.py" fix "$work/results-patched" || rc=1
exit $rc
