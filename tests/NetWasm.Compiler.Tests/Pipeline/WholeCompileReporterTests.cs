// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Tests.Pipeline;

public sealed class WholeCompileReporterTests
{
    private static readonly CompilationInputs Last = new([new("App", new(1, 1), null)]);
    private static readonly EarlyCutoffEmission Declined = EarlyCutoffEmission.Declined("a unit is gone", "the edit of App.Page.Show needs more");

    [Fact]
    public void AnEditIsToldWhyItWaits() => Assert.Equal(
        [(LogLevel.Information, "NetWasm: Compiling the whole application for this edit: the edit of App.Page.Show needs more.")], Report(["App"], Last));

    [Fact]
    public void AFirstBuildAndOneThatTakesNoEditsAreNot()
    {
        Assert.Empty(Report(["App"], CompilationInputs.Empty));
        Assert.Empty(Report([], Last));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reporter = new WholeCompileReporter(new Logger());

        Assert.Throws<ArgumentNullException>("logger", () => new WholeCompileReporter(null!));
        Assert.Throws<ArgumentNullException>("options", () => reporter.Report(null!, Last, Declined));
        Assert.Throws<ArgumentNullException>("last", () => reporter.Report(EmissionFixtures.Options, null!, Declined));
        Assert.Throws<ArgumentNullException>("declined", () => reporter.Report(EmissionFixtures.Options, Last, null!));
    }

    private static List<(LogLevel Level, string Message)> Report(string[] assemblies, CompilationInputs last)
    {
        var logger = new Logger();
        new WholeCompileReporter(logger).Report(EmissionFixtures.Options with { HotReloadAssemblies = [.. assemblies] }, last, Declined);
        return logger.Entries;
    }

    private sealed class Logger : ILogger<WholeCompileReporter>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, formatter(state, exception)));
    }
}
