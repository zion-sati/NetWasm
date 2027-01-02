// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Cli;

// Writes what nwc reports to its console as csc writes it: progress as plain
// lines, and diagnostics as "error NW1234: message", which MSBuild reads as an
// error or a warning with its code. Only nwc's own entries, the compiler's
// progress, wasm-opt's start and end, and the warnings and errors the
// compilation pipeline reports to the build (NW1016 to NW1019) reach it;
// the rest of the compiler's logging stays in its diagnostic log.
internal sealed class NwcConsoleLoggerProvider(IConsole console) : ILoggerProvider
{
    public const string ProgressCategory = "NetWasm.Compiler.Diagnostics.CompilerDiagnosticProgressReporter";
    public const string OptimizationCategory = "NetWasm.Compiler.ComponentModel.Linking.ReportingComponentCoreModuleOptimizer";
    private const string NwcCategoryPrefix = "NetWasm.Compiler.Cli.";
    private const string PipelineCategoryPrefix = "NetWasm.Compiler.Pipeline.";
    // Code splitting's NW1022 warnings: a LazyModule.LoadAsync call the build cannot split.
    private const string SplittingCategoryPrefix = "NetWasm.Compiler.Splitting.";

    // Why an edit under dotnet watch takes longer than the others.
    private static readonly string WholeCompileCategory = typeof(WholeCompileReporter).FullName!;

    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));

    public static bool Shows(string? category, LogLevel level) =>
        level >= LogLevel.Information && category is not null &&
        (category is ProgressCategory or OptimizationCategory || category == WholeCompileCategory ||
            category.StartsWith(NwcCategoryPrefix, StringComparison.Ordinal) ||
            level >= LogLevel.Warning && (category.StartsWith(PipelineCategoryPrefix, StringComparison.Ordinal) ||
                category.StartsWith(SplittingCategoryPrefix, StringComparison.Ordinal)));

    public ILogger CreateLogger(string categoryName) => new Logger(_console);

    public void Dispose()
    {
    }

    private sealed class Logger(IConsole console) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            var message = formatter(state, exception);
            console.WriteLine(logLevel switch
            {
                LogLevel.Warning => $"warning {Code(eventId)}: {message}",
                LogLevel.Error or LogLevel.Critical => $"error {Code(eventId)}: {message}",
                _ => message,
            });
        }

        private static string Code(EventId eventId) => eventId.Name ?? $"NW{eventId.Id:0000}";
    }
}
