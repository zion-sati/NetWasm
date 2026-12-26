// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Cuts;

// Code that only a value the program never has would run is left out, and so is the code after an instruction that never ends
// (VALUE_SET_REACHABILITY_DESIGN.md). What only that code
// called is gone from the next round's program. The generic cycle cutoff's bodies are no program code, and nothing may rewrite
// them.
internal sealed class WithheldCodeReducer(
    IValueFlowRunner runner,
    IWithheldArmFinder arms,
    IWithheldRestFinder rests,
    IWithheldCodeCutter cutter) : IReachableProgramReducer
{
    private readonly IValueFlowRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    private readonly IWithheldArmFinder _arms = arms ?? throw new ArgumentNullException(nameof(arms));
    private readonly IWithheldRestFinder _rests = rests ?? throw new ArgumentNullException(nameof(rests));
    private readonly IWithheldCodeCutter _cutter = cutter ?? throw new ArgumentNullException(nameof(cutter));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        var found = _runner.Run(program, roots, [ValueFlowScope.EnumsBooleansAndNull]).Results[0];
        return found.Methods
            .Where(static method => method.Body.Body.GenericRecursion is null)
            .Select(method => KeyValuePair.Create(method.Body.Method.CanonicalName,
                (method.Body.Body, Arms: _arms.Find(method, found.Graph).Select(static arm => arm.Target).Distinct().ToImmutableArray(),
                    Rests: _rests.Find(method))))
            .Where(static method => !method.Value.Arms.IsEmpty || !method.Value.Rests.IsEmpty)
            .ToImmutableDictionary(static method => method.Key, method => _cutter.Cut(method.Value.Body, method.Value.Arms, method.Value.Rests),
                StringComparer.Ordinal);
    }
}
