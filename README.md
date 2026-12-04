# xharness-crash-report-wait-repro

`CrashSnapshotReporter.EndCaptureAsync` (dotnet/xharness, simulator path) stops waiting at the first new crash report, even one that is unrelated to the app. On a simulator, system daemons often write `.ips` files first, so the app's own report, which ReportCrash writes about 18 s after the crash, is never collected, although the 30 s crash budget would have covered it.

Upstream issue: [dotnet/xharness#1834](https://github.com/dotnet/xharness/issues/1834)
CI: [run 47397456001](https://github.com/TheCodeTraveler/xharness-crash-report-wait-repro/actions/runs/47397456001)

## Repro

```bash
./scripts/repro.sh   # needs bash, git, python3, internet; macOS or Linux
```

It checks out dotnet/xharness at `3aef03a84ca48d693e99157858c6d5d1f0b9ee57` (`3aef03a8` is main and the commit of the latest published xharness `11.0.0-prerelease.26569.1`, per its dotnet-eng nuspec `commit=3aef03a8`; the real-world runs used `26556.1`, whose `CrashSnapshotReporter.cs` is byte-identical, unchanged since dotnet/xharness#1696, which added matching but kept the `break`), with the SDK `11.0.100-rc.1.26420.103` that xharness's `global.json` selects, adds one xunit file ([tests/CrashSnapshotReporterWaitRepro.cs](tests/CrashSnapshotReporterWaitRepro.cs)) and runs the real `CrashSnapshotReporter` against a fake `$HOME/Library/Logs/DiagnosticReports`:

1. `StartCaptureAsync` on an empty directory.
2. Optionally, an unrelated `assistantd-*.ips` appears.
3. The app's `Sample-*.ips` (matching bundle id and process name) appears 3 s later.
4. `EndCaptureAsync(10 s)`.

## Observed vs expected

- Observed: `EndCaptureAsync(10 s)` returns in ~0 s with `MatchedReport == null`, although the app report appears at 3 s.
- Expected: it keeps polling until the app report appears at 3 s and matches it.

The 3 s and 10 s stand in for the real ~18 s and 30 s.

## Cases

| Case | Setup | Case passes when |
|---|---|---|
| bug | unmodified xharness, unrelated report present | returns in ~0 s, `MatchedReport` is null, app report written 3 s later |
| control | same, no unrelated report | waits ~3 s, `MatchedReport` is the app report |
| fix | [patched copy](patches/wait-for-matching-report.patch), same scenario as bug | waits ~3 s, `MatchedReport` is the app report |

Each scenario writes `results/<scenario>.json`; `scripts/assert-leg.py` judges it and fails when the file is missing. The workflow ([.github/workflows/repro.yml](.github/workflows/repro.yml)) is green only when the bug case shows the bug and the control and fix cases are clean. The job summary has a table of expected vs observed per case.

CI result ([run 47397456001](https://github.com/TheCodeTraveler/xharness-crash-report-wait-repro/actions/runs/47397456001)): bug 0.009 s / no match; control 4.03 s / matched; fix 3.02 s / matched.

## Real-world evidence

On a real run (iOS 27.1 simulator, 30 s budget) xharness logged `Found 6 new crash report(s)` at once, all from system daemons, and finished; the app's `.ips` appeared 18 s later. In CI, 61 of 61 iOS 27.2 runs and 47 of 47 iOS 18.6 runs already had a new daemon report at the check.

## Root cause

[`CrashSnapshotReporter.cs`](https://github.com/dotnet/xharness/blob/3aef03a84ca48d693e99157858c6d5d1f0b9ee57/src/Microsoft.DotNet.XHarness.iOS.Shared/CrashSnapshotReporter.cs#L90-L158): the loop polls only while `newCrashFiles.Count == 0`; once any new file exists it processes them and breaks unconditionally, whether or not one matched the app.

## Recommended fix

Process each new file once and keep polling until a report matches the app or the timeout elapses. See [the patch](patches/wait-for-matching-report.patch). Filtering simulator reports to this simulator's UDID would help further.

Related: dotnet/xharness#1672 (device path, stale reports).
