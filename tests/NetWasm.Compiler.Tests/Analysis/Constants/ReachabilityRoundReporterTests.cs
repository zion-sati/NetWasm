// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class ReachabilityRoundReporterTests
{
    [Fact]
    public void EachRoundReportsTheMethodsAndFactsItAddedAndRemovedAgainstTheRoundBefore()
    {
        var body = ConstantArgumentProgramReducerTests.Managed();
        var program = ConstantArgumentProgramReducerTests.Program(body);
        var logger = new CompilerTestLogger<ReachabilityRoundReporter>();
        var reporter = new ReachabilityRoundReporter(logger);
        var shape = Named("Shape");
        var circle = Named("Circle");
        var square = Named("Square");
        var area = new MethodInstanceModel(
            new(new(new("Test"), 0x06000001), new EntityKey(new("Test"), 0x02000001), "Area", false, null!, 0)
            {
                IsVirtual = true,
            },
            shape, [], null!);

        var first = reporter.Observe(1, program with
        {
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.Add("Kept", body).Add("Dropped", body).ToProgramDictionary(),
            AllocatedTypes = [circle, square],
            DispatchCallSites = ImmutableDictionary<string, DispatchCallSiteModel>.Empty
                .Add("Kept@1", new("Kept", 1, area, [new(circle, area), new(square, area)])).ToProgramDictionary(),
        }, 3, null);
        Assert.Equal(
            [
                "Closure 1: 3 methods, 3 added and 0 removed since the round before, 3 bodies rewritten after it",
                "Closure 1 facts since the round before: 2 allocated types (2 added, 0 removed); " +
                "1 dispatch sites (1 added, 0 removed); 2 site targets (2 added, 0 removed)",
            ],
            logger.Messages);

        // Square's last allocation goes: the methods stay, the site keeps only Circle, and a new site appears.
        var second = reporter.Observe(2, program with
        {
            ConstructedMethods = ImmutableDictionary<string, ManagedMethodBody>.Empty.Add("Kept", body).Add("New", body).ToProgramDictionary(),
            AllocatedTypes = [circle],
            DispatchCallSites = ImmutableDictionary<string, DispatchCallSiteModel>.Empty
                .Add("Kept@1", new("Kept", 1, area, [new(circle, area)]))
                .Add("New@4", new("New", 4, area, [new(circle, area)])).ToProgramDictionary(),
        }, 0, first);
        Assert.Equal(
            [
                "Closure 2: 3 methods, 1 added and 1 removed since the round before, 0 bodies rewritten after it",
                "Closure 2 facts since the round before: 1 allocated types (0 added, 1 removed); " +
                "2 dispatch sites (1 added, 0 removed); 2 site targets (1 added, 1 removed)",
            ],
            logger.Messages[2..]);
        Assert.Equal(3, second!.Names.Count);
    }

    [Fact]
    public void ALogWithoutTraceEntriesGetsTheMethodsButNotTheFacts()
    {
        var body = ConstantArgumentProgramReducerTests.Managed();
        var program = ConstantArgumentProgramReducerTests.Program(body) with
        {
            AllocatedTypes = [Named("Circle")],
        };
        var logger = new DebugLogger();
        var reporter = new ReachabilityRoundReporter(logger);

        var first = reporter.Observe(1, program, 0, null);
        var second = reporter.Observe(2, program, 0, first);

        Assert.Equal(
            [
                "Closure 1: 1 methods, 1 added and 0 removed since the round before, 0 bodies rewritten after it",
                "Closure 2: 1 methods, 0 added and 0 removed since the round before, 0 bodies rewritten after it",
            ],
            logger.Messages);
        Assert.Empty(second!.AllocatedTypes);
        Assert.Empty(second.SiteTargets);
    }

    [Fact]
    public void ACompileNoLoggerWatchesKeepsNothing()
    {
        var program = ConstantArgumentProgramReducerTests.Program(ConstantArgumentProgramReducerTests.Managed());
        Assert.Null(new ReachabilityRoundReporter(new DisabledLogger()).Observe(1, program, 0, null));
        Assert.Null(UntrackedRounds.Instance.Observe(1, program, 0, null));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityRoundReporter(null!));
    }

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(new("Test"), "Test", name, false);

    // The diagnostic log of a timing run: debug entries and above.
    private sealed class DebugLogger : Microsoft.Extensions.Logging.ILogger<ReachabilityRoundReporter>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) =>
            logLevel >= Microsoft.Extensions.Logging.LogLevel.Debug;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId,
            TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) Messages.Add(formatter(state, exception));
        }
    }

    private sealed class DisabledLogger : Microsoft.Extensions.Logging.ILogger<ReachabilityRoundReporter>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => false;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId,
            TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            throw new InvalidOperationException("a disabled logger takes no entries");
    }
}
