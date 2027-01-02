// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Tasks.MsBuild;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

// A build whose wasm-opt gets fewer threads for lack of memory says why it takes longer (zion-sati/NetWasm#237).
public sealed class WasmOptThreadLimitReporterTests
{
    [Fact]
    public void ALimitNamesItsReasonAndTheVariableThatChangesIt()
    {
        var logger = new RecordingLogger();

        new WasmOptThreadLimitReporter(logger).Report(4, 16);

        Assert.Equal(
            (LogLevel.Information, "NetWasm: wasm-opt runs 4 of 16 threads, because the free memory may not be enough for " +
                "more. This takes longer and writes the same module. To choose the number yourself, set the environment " +
                "variable BINARYEN_CORES."),
            Assert.Single(logger.Entries));
        Assert.True(MsBuildProgressLoggerProvider.Shows(MsBuildProgressLoggerProvider.OptimizationCategory, logger.Entries[0].Level));
    }

    [Fact]
    public void ALoggerIsRequired() =>
        Assert.Throws<ArgumentNullException>("logger", () => new WasmOptThreadLimitReporter(null!));

    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, formatter(state, exception)));
    }
}
