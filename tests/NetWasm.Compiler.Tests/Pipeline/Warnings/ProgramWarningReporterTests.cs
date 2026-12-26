// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Tests.Pipeline.Warnings;

public sealed class ProgramWarningReporterTests
{
    [Fact]
    public void EachWarningIsLoggedUnderItsCode()
    {
        var logger = new Logger();

        new ProgramWarningReporter(logger).Report(
            [new(DiagnosticCode.MissingApi, "Unit.A()", "first {0}"), new(DiagnosticCode.UntypedDelegateMarshalling, "Unit.B()", "second")]);

        Assert.Equal(
            [(LogLevel.Warning, new EventId(1016, "NW1016"), "first {0}"), (LogLevel.Warning, new EventId(1029, "NW1029"), "second")],
            logger.Entries);
        Assert.Equal(["NW1016", "NW1029"], logger.Entries.Select(static entry => entry.Id.Name));
    }

    [Fact]
    public void NeedsALogger() => Assert.Throws<ArgumentNullException>("logger", static () => new ProgramWarningReporter(null!));

    private sealed class Logger : ILogger<ProgramWarningReporter>
    {
        public List<(LogLevel Level, EventId Id, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, eventId, formatter(state, exception)));
    }
}
