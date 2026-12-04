// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.Logging;
using System;
using System.Threading;

namespace NetWasm.Compiler.Diagnostics;

// What the compiler's process has done so far: the CPU time of every thread, the bytes every thread allocated, the
// collections of each generation and how long they paused the program.
internal readonly record struct CompilerWorkSnapshot(
    TimeSpan Cpu,
    long Allocated,
    int Gen0Collections,
    int Gen1Collections,
    int Gen2Collections,
    TimeSpan Paused);

internal interface ICompilerWorkReader
{
    CompilerWorkSnapshot Read();
}

internal sealed class ProcessCompilerWorkReader : ICompilerWorkReader
{
    public CompilerWorkSnapshot Read() => new(
        Environment.CpuUsage.TotalTime,
        GC.GetTotalAllocatedBytes(precise: false),
        GC.CollectionCount(0),
        GC.CollectionCount(1),
        GC.CollectionCount(2),
        GC.GetTotalPauseDuration());
}

// Ends each compilation's diagnostic log with what the compilation cost in CPU, allocation and collections, read at its
// start and at its end: the numbers that compare two compilers on a machine whose load makes wall time unreliable.
// The process's counters include whatever else runs in it at the same time.
internal sealed class WorkTotalsProgressReporter(
    ICompilerProgressReporter inner,
    ICompilerWorkReader work,
    ILogger<WorkTotalsProgressReporter> logger) : ICompilerProgressReporter
{
    private const double Megabyte = 1024d * 1024;

    private static readonly Action<ILogger, double, double, int, int, int, double, Exception?> LogTotals =
        LoggerMessage.Define<double, double, int, int, int, double>(
            LogLevel.Information,
            new EventId(4008, "CompilerWorkTotals"),
            "Compilation totals: {CpuMilliseconds:F0} ms CPU, {Allocated:F0} MB allocated, {Gen0} gen0, {Gen1} gen1 " +
            "and {Gen2} gen2 collections, {PausedMilliseconds:F0} ms GC pause");

    private readonly ICompilerProgressReporter _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly ICompilerWorkReader _work = work ?? throw new ArgumentNullException(nameof(work));
    private readonly ILogger<WorkTotalsProgressReporter> _logger =
        logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly Lock _gate = new();
    private CompilerWorkSnapshot? _started;

    public void Report(CompilerProgressStage stage)
    {
        _inner.Report(stage);
        if (!_logger.IsEnabled(LogLevel.Information)) return;
        CompilerWorkSnapshot started;
        lock (_gate)
        {
            if (stage == CompilerProgressStage.Start)
            {
                _started = _work.Read();
                return;
            }
            if (stage is not (CompilerProgressStage.Complete or CompilerProgressStage.Failed) || _started is null)
            {
                return;
            }
            started = _started.Value;
            _started = null;
        }
        var ended = _work.Read();
        LogTotals(_logger, (ended.Cpu - started.Cpu).TotalMilliseconds,
            (ended.Allocated - started.Allocated) / Megabyte, ended.Gen0Collections - started.Gen0Collections, ended.Gen1Collections - started.Gen1Collections,
            ended.Gen2Collections - started.Gen2Collections, (ended.Paused - started.Paused).TotalMilliseconds, null);
    }
}
