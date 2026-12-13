// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.Logging;
using NetWasm.Compiler.Diagnostics;
using System.Collections.Generic;

namespace NetWasm.Compiler.Tests.Diagnostics;

public sealed class WorkTotalsProgressReporterTests
{
    private const long Megabyte = 1L << 20;

    [Theory]
    [InlineData(CompilerProgressStage.Complete)]
    [InlineData(CompilerProgressStage.Failed)]
    public void AnEndedCompilationLogsWhatItCostSinceItStarted(CompilerProgressStage end)
    {
        var (reporter, inner, work, logger) = Create();
        work.Next = new(TimeSpan.FromSeconds(1), 10 * Megabyte, 1, 1, 1, TimeSpan.FromMilliseconds(5));
        reporter.Report(CompilerProgressStage.Start);
        work.Next = new(TimeSpan.FromSeconds(4), 74 * Megabyte, 9, 4, 2, TimeSpan.FromMilliseconds(25));
        reporter.Report(CompilerProgressStage.Metadata);

        reporter.Report(end);

        Assert.Equal([CompilerProgressStage.Start, CompilerProgressStage.Metadata, end], inner.Stages);
        Assert.Equal(["Compilation totals: 3000 ms CPU, 64 MB allocated, 8 gen0, 3 gen1 and 1 gen2 collections, " +
            "20 ms GC pause"], logger.Messages);
        Assert.Equal(2, work.Reads);
    }

    // An end without a start, a second end after the first, and a log that takes no entries: nothing is read or
    // logged.
    [Fact]
    public void LogsOnlyAnEndThatFollowsAStart()
    {
        var (reporter, inner, work, logger) = Create();
        reporter.Report(CompilerProgressStage.Complete);
        reporter.Report(CompilerProgressStage.Start);
        reporter.Report(CompilerProgressStage.Complete);
        reporter.Report(CompilerProgressStage.Failed);
        logger.Enabled = false;
        reporter.Report(CompilerProgressStage.Start);
        reporter.Report(CompilerProgressStage.Complete);

        Assert.Equal(6, inner.Stages.Count);
        Assert.Single(logger.Messages);
        Assert.Equal(2, work.Reads);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var inner = new RecordingReporter();
        var work = new SequencedWork();
        var logger = new RecordingLogger();
        Assert.Throws<ArgumentNullException>(() => new WorkTotalsProgressReporter(null!, work, logger));
        Assert.Throws<ArgumentNullException>(() => new WorkTotalsProgressReporter(inner, null!, logger));
        Assert.Throws<ArgumentNullException>(() => new WorkTotalsProgressReporter(inner, work, null!));
    }

    [Fact]
    public void TheProcessReaderReportsThisProcess()
    {
        var reader = new ProcessCompilerWorkReader();
        var before = reader.Read();
        // The reader's allocation count is the imprecise one, which advances an allocation context at a time: one
        // allocation that fits the thread's current context adds nothing (a sweep's shard saw no change after 1 TB of
        // allocations). Allocating until it advances, at most 64 MB, still shows that it counts this process.
        for (var chunk = 0; chunk < 1024 && reader.Read().Allocated == before.Allocated; chunk++)
        {
            GC.KeepAlive(new byte[1 << 16]);
        }
        GC.Collect(0);
        var after = reader.Read();

        Assert.True(after.Cpu >= before.Cpu, $"CPU {before.Cpu} then {after.Cpu}");
        Assert.True(after.Allocated > before.Allocated, $"allocated {before.Allocated} then {after.Allocated}");
        Assert.True(after.Gen0Collections > before.Gen0Collections, $"gen0 {before.Gen0Collections} then {after.Gen0Collections}");
        Assert.True(after.Gen1Collections >= before.Gen1Collections, $"gen1 {before.Gen1Collections} then {after.Gen1Collections}");
        Assert.True(after.Gen2Collections >= before.Gen2Collections, $"gen2 {before.Gen2Collections} then {after.Gen2Collections}");
        Assert.True(after.Paused >= before.Paused, $"paused {before.Paused} then {after.Paused}");
    }

    private static (WorkTotalsProgressReporter Reporter, RecordingReporter Inner, SequencedWork Work,
        RecordingLogger Logger) Create()
    {
        var inner = new RecordingReporter();
        var work = new SequencedWork();
        var logger = new RecordingLogger();
        return (new WorkTotalsProgressReporter(inner, work, logger), inner, work, logger);
    }

    private sealed class SequencedWork : ICompilerWorkReader
    {
        public CompilerWorkSnapshot Next { get; set; }

        public int Reads { get; private set; }

        public CompilerWorkSnapshot Read()
        {
            Reads++;
            return Next;
        }
    }

    private sealed class RecordingReporter : ICompilerProgressReporter
    {
        public List<CompilerProgressStage> Stages { get; } = [];

        public void Report(CompilerProgressStage stage) => Stages.Add(stage);
    }

    private sealed class RecordingLogger : ILogger<WorkTotalsProgressReporter>
    {
        public bool Enabled { get; set; } = true;

        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => Enabled && logLevel == LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }
}
