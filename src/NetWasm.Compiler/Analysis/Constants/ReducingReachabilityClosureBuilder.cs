// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class ReducingReachabilityClosureBuilder(
    IReachabilityClosureBuilder inner,
    IReachableProgramReducer reducer,
    IAnalysisStepRecorder steps,
    ICompilerMemoryReleaser memory,
    IReachabilityRoundObserver rounds,
    ISettledProgramChecker settled) : IReachabilityClosureBuilder
{
    private readonly IReachabilityClosureBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IReachableProgramReducer _reducer = reducer ?? throw new ArgumentNullException(nameof(reducer));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));
    private readonly ICompilerMemoryReleaser _memory = memory ?? throw new ArgumentNullException(nameof(memory));
    private readonly IReachabilityRoundObserver _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly ISettledProgramChecker _settled = settled ?? throw new ArgumentNullException(nameof(settled));

    public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
    {
        ArgumentNullException.ThrowIfNull(requestedExports);
        var exports = requestedExports.ToArray();
        roots ??= ReachabilityRoots.Empty;
        var bodies = rewrittenBodies ?? ImmutableDictionary<string, CilMethodBody>.Empty;
        ReachabilityRoundMethods? previous = null;
        for (var round = 1; ; round++)
        {
            var program = _steps.Record($"closure {round}", () => _inner.Build(entryPoint, exports, roots, bodies));
            var reduced = _steps.Record($"reduction {round}", () => _reducer.Reduce(program, roots));
            previous = _rounds.Observe(round, program, reduced.Count, previous);
            if (reduced.IsEmpty && _settled.Check(program, roots)) return program;
            // The next closure cuts the instance again, its cut body taking the rewrite's place, so the rounds would
            // never end; or it compiles the instance, and the rewrite would throw where its code runs.
            if (reduced.Values.FirstOrDefault(static body => body.GenericRecursion is not null) is { } cut)
            {
                throw new InvalidOperationException(
                    $"A reduction rewrote the generic cycle cutoff's body of '{cut.GenericRecursion!.Method}'.");
            }
            bodies = bodies.SetItems(reduced);
            // The next round rebuilds the closure, so this one's is garbage: the collector's committed memory goes
            // back before it, rather than accumulating across rounds.
            program = null!;
            _memory.Release();
        }
    }
}
