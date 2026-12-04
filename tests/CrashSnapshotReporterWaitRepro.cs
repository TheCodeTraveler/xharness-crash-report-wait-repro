// Copied into tests/Microsoft.DotNet.XHarness.iOS.Shared.Tests of a dotnet/xharness checkout.
using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.DotNet.XHarness.Common.Logging;
using Microsoft.DotNet.XHarness.iOS.Shared.Execution;
using Microsoft.DotNet.XHarness.iOS.Shared.Logging;
using Moq;
using Xunit;

namespace Microsoft.DotNet.XHarness.iOS.Shared.Tests;

// Each scenario records what it observed in $REPRO_RESULTS_DIR/<scenario>.json; scripts/assert-leg.py judges it,
// so a test that did not run cannot pass.
public class CrashSnapshotReporterWaitRepro
{
    const string appName = "Sample";
    const string appBundleId = "com.example.sample";
    const int appReportDelaySeconds = 3;
    const int crashBudgetSeconds = 10;

    [Fact]
    public Task UnrelatedReportAppearsFirst() => RunScenarioAsync("unrelated-report-first", writeUnrelatedReport: true);

    [Fact]
    public Task OnlyAppReportAppears() => RunScenarioAsync("app-report-only", writeUnrelatedReport: false);

    static async Task RunScenarioAsync(string scenario, bool writeUnrelatedReport)
    {
        var resultsDirectory = Environment.GetEnvironmentVariable("REPRO_RESULTS_DIR")
            ?? throw new InvalidOperationException("REPRO_RESULTS_DIR is not set");
        Directory.CreateDirectory(resultsDirectory);

        var fakeHome = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var reportsDirectory = Path.Combine(fakeHome, "Library", "Logs", "DiagnosticReports");
        Directory.CreateDirectory(reportsDirectory);
        var xcodeRoot = Path.Combine(fakeHome, "Xcode");
        Directory.CreateDirectory(xcodeRoot);

        var originalHome = Environment.GetEnvironmentVariable("HOME");
        Environment.SetEnvironmentVariable("HOME", fakeHome);
        try
        {
            var processManager = new Mock<IMlaunchProcessManager>();
            processManager.SetupGet(x => x.XcodeRoot).Returns(xcodeRoot);

            var logs = new Mock<ILogs>();
            logs.Setup(x => x.Create(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool?>()))
                .Returns(() => Mock.Of<IFileBackedLog>());
            logs.Setup(x => x.AddFile(It.IsAny<string>(), It.IsAny<string>()))
                .Returns((string path, string _) => Mock.Of<IFileBackedLog>(log => log.FullPath == path));

            var reporter = new CrashSnapshotReporter(
                processManager.Object,
                Mock.Of<ILog>(),
                logs.Object,
                isDevice: false,
                deviceName: null,
                new AppBundleInformation(appName, appBundleId, "/tmp", "/tmp", supports32b: false));

            await reporter.StartCaptureAsync();

            if (writeUnrelatedReport)
            {
                WriteReport(reportsDirectory, "assistantd-2026-12-01-000000.ips", "assistantd", "com.apple.assistantd", pid: 100);
            }

            var appReportName = $"{appName}-2026-12-01-000003.ips";
            var appReportWriter = Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(appReportDelaySeconds));
                WriteReport(reportsDirectory, appReportName, appName, appBundleId, pid: 200);
            });

            var stopwatch = Stopwatch.StartNew();
            await reporter.EndCaptureAsync(TimeSpan.FromSeconds(crashBudgetSeconds));
            var endCaptureSeconds = stopwatch.Elapsed.TotalSeconds;

            await appReportWriter;

            File.WriteAllText(Path.Combine(resultsDirectory, scenario + ".json"), JsonSerializer.Serialize(new
            {
                scenario,
                endCaptureSeconds,
                crashBudgetSeconds,
                appReportDelaySeconds,
                reportsCreatedDuringRun = reporter.CaptureDiagnostics.ReportsCreatedDuringRun,
                matchedReport = reporter.CaptureDiagnostics.MatchedReport?.Name,
                appReportOnDiskAfterwards = File.Exists(Path.Combine(reportsDirectory, appReportName)),
            }));
        }
        finally
        {
            Environment.SetEnvironmentVariable("HOME", originalHome);
            Directory.Delete(fakeHome, recursive: true);
        }
    }

    static void WriteReport(string directory, string fileName, string processName, string bundleId, int pid)
    {
        var header = JsonSerializer.Serialize(new { app_name = processName, bundleID = bundleId, bug_type = "309", timestamp = "2026-12-01 00:00:00.00 +0000" });
        var body = JsonSerializer.Serialize(new { pid, procName = processName });
        File.WriteAllText(Path.Combine(directory, fileName), header + "\n" + body);
    }
}
