// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.Stages;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// Analyzes a program that edits may take the place of: it notes where calls can wait in it, and stops a program that
/// cannot take the running one's place.
/// </summary>
internal sealed class RunningProgramAnalysisStage(
    ICompilationAnalysisStage inner,
    IFieldRepositoryFactory fields,
    ISuspensionCollector suspensions,
    IEnumerable<IProgramObstacleFinder> obstacles) : ICompilationAnalysisStage
{
    private readonly ICompilationAnalysisStage _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IFieldRepositoryFactory _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ISuspensionCollector _suspensions = suspensions ?? throw new ArgumentNullException(nameof(suspensions));
    private readonly IProgramObstacleFinder[] _obstacles = [.. obstacles ?? throw new ArgumentNullException(nameof(obstacles))];

    public AnalyzedCompilation Analyze(CompilationRun run, ProgramMetadata metadata, CompilationPreparation prepared)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(prepared);
        var analyzed = _inner.Analyze(run, metadata, prepared);
        if (run.Options.HotReloadAssemblies.IsEmpty) return analyzed;
        var program = analyzed.Program with
        {
            Suspensions = _suspensions.Collect(analyzed.Program.Methods.Values.Concat(analyzed.Program.ConstructedMethods.Values),
                run.Options.HotReloadAssemblies.ToFrozenSet(StringComparer.Ordinal),
                _fields.Create(metadata.Snapshot)),
        };
        if (prepared.Running is { } running &&
            _obstacles.Select(finder => finder.Find(new(metadata.Inputs!.Previous, running, program))).FirstOrDefault(static found => found is not null) is { } obstacle)
        {
            throw new RunningProgramObstacleException(obstacle);
        }
        return analyzed with { Program = program };
    }
}
