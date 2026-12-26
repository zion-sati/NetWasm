// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Analysis.ValueSets;

// Analyzes the first program the closure builds, before any reduction removes code that a value's absence would have kept
// out from the start, and puts the report on every program it returns. The program is otherwise the closure's.
internal sealed class ValueSetReportingClosureBuilder(
    IReachabilityClosureBuilder inner,
    IValueSetAnalyzer analyzer,
    IAnalysisStepRecorder steps) : IReachabilityClosureBuilder
{
    private readonly IReachabilityClosureBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IValueSetAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));
    private ValueSetReport? _report;

    public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
    {
        var program = _inner.Build(entryPoint, requestedExports, roots, rewrittenBodies);
        _report ??= _steps.Record("value sets", () => _analyzer.Analyze(program, roots ?? ReachabilityRoots.Empty));
        return program with { ValueSets = _report };
    }
}
