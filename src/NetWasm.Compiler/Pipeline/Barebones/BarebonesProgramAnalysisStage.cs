// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal sealed class BarebonesProgramAnalysisStage(
    IBarebonesProgramChecker checker, IHidingDeleteReporter hidingDeletes, IProgramAnalysisStage analysis) : IProgramAnalysisStage
{
    private readonly IBarebonesProgramChecker _checker = checker ?? throw new ArgumentNullException(nameof(checker));
    private readonly IHidingDeleteReporter _hidingDeletes = hidingDeletes ?? throw new ArgumentNullException(nameof(hidingDeletes));
    private readonly IProgramAnalysisStage _analysis = analysis ?? throw new ArgumentNullException(nameof(analysis));

    public ReachableProgram Analyze(CompilationRun run, ProgramMetadata metadata, CompilationPreparation prepared)
    {
        // First, so that it names every site before a type that a later site alone needs is found missing.
        var facts = _checker.Check(run, metadata);
        _hidingDeletes.Report(metadata.Snapshot, metadata.Symbols);
        var program = prepared with { World = prepared.World with { Throws = facts.UsesExceptions } };
        return _analysis.Analyze(run, metadata, program) with { Barebones = true, BarebonesExceptions = facts.UsesExceptions };
    }
}
