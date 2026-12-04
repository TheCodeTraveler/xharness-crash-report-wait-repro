#!/usr/bin/env bash
# Usage: run-xunit.sh <xharness-checkout> <results-dir> [patch-file]
set -euo pipefail
checkout="$(cd "$1" && pwd)"
results_dir="$(mkdir -p "$2" && cd "$2" && pwd)"
patch_file="${3:-}"
repo_root="$(cd "$(dirname "$0")/.." && pwd)"
tests_project="$checkout/tests/Microsoft.DotNet.XHarness.iOS.Shared.Tests"

cp "$repo_root/tests/CrashSnapshotReporterWaitRepro.cs" "$tests_project/"
if [ -n "$patch_file" ]; then
  git -C "$checkout" apply "$patch_file"
fi

export REPRO_RESULTS_DIR="$results_dir"
(cd "$checkout" && ./.dotnet/dotnet test tests/Microsoft.DotNet.XHarness.iOS.Shared.Tests/Microsoft.DotNet.XHarness.iOS.Shared.Tests.csproj \
  -c Release --filter "FullyQualifiedName~CrashSnapshotReporterWaitRepro")
