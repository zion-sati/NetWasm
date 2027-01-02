// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.ValueSets.Reach;

namespace NetWasm.Compiler.Analysis.ValueSets;

// Runs the value flow over a finished program three times: taking every branch both ways, then by its enum and bool values,
// then by null as well. The first is what the others are compared with, so what only this analysis's own reading of calls
// leaves out is not counted as found.
internal sealed class ValueSetAnalyzer(IValueFlowRunner runner, IValueSetRunReporter reporter) : IValueSetAnalyzer
{
    private static readonly ImmutableArray<ValueFlowScope> Scopes =
        [ValueFlowScope.Nothing, ValueFlowScope.EnumsAndBooleans, ValueFlowScope.EnumsBooleansAndNull];

    private readonly IValueFlowRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    private readonly IValueSetRunReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));

    public ValueSetReport Analyze(ReachableProgram program, ReachabilityRoots roots)
    {
        var (bodies, results) = _runner.Run(program, roots, Scopes);
        return new(bodies.Length, bodies.Sum(static body => (long)body.Body.NonNopInstructionCount),
            [.. Scopes.Zip(results, (scope, found) => _reporter.Report(scope.Follows, found, bodies))]);
    }
}
