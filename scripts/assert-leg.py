#!/usr/bin/env python3
"""Judge one leg from the JSON the xunit scenario wrote. Missing results fail the leg."""
import json
import os
import sys

LEGS = {
    # leg: (scenario file, expectation text, check)
    "bug": ("unrelated-report-first", "unmodified xharness: EndCaptureAsync returns within ~1 s with no matched report, although the app report lands at 3 s (budget 10 s)"),
    "control": ("app-report-only", "unmodified xharness, no unrelated report: waits ~3 s and matches the app report"),
    "fix": ("unrelated-report-first", "patched xharness, same scenario as bug: waits ~3 s and matches the app report"),
}


def judge(leg, r):
    if leg == "bug":
        return r["endCaptureSeconds"] < 1.0 and r["matchedReport"] is None and r["appReportOnDiskAfterwards"]
    return 2.5 <= r["endCaptureSeconds"] < r["crashBudgetSeconds"] and r["matchedReport"] == "Sample-2026-12-01-000003.ips"


def main():
    leg, results_dir = sys.argv[1], sys.argv[2]
    scenario, expected = LEGS[leg]
    path = os.path.join(results_dir, scenario + ".json")
    if not os.path.exists(path):
        observed, ok = f"MISSING {path}: the test did not run", False
    else:
        with open(path) as f:
            r = json.load(f)
        ok = judge(leg, r)
        observed = f"EndCaptureAsync took {r['endCaptureSeconds']:.2f} s, matchedReport={r['matchedReport']}, appReportOnDiskAfterwards={r['appReportOnDiskAfterwards']}"
    row = f"| {leg} | {expected} | {observed} | {'PASS' if ok else 'FAIL'} |"
    print(row)
    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        with open(summary, "a") as f:
            if leg == "bug":
                f.write("| Leg | Expected | Observed | Result |\n|---|---|---|---|\n")
            f.write(row + "\n")
    sys.exit(0 if ok else 1)


main()
