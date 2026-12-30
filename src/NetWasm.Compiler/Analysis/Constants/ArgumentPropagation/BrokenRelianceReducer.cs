// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// What resolves a contradiction (Contradictions.ContradictionResolvingReducer): code no value leads to is cut again, which
// keeps every specialization. Where nothing is cut, or the cut did not keep a method from being contradicted again, the
// method's specialization is taken back: each round builds the program anew, and such code can come back in every one.
internal sealed class BrokenRelianceReducer(
    ConstantReliances reliances,
    IReachableProgramReducer cut,
    IReachableProgramReducer withdrawal) : IReachableProgramReducer
{
    private readonly ConstantReliances _reliances = reliances ?? throw new ArgumentNullException(nameof(reliances));
    private readonly IReachableProgramReducer _cut = cut ?? throw new ArgumentNullException(nameof(cut));
    private readonly IReachableProgramReducer _withdrawal = withdrawal ?? throw new ArgumentNullException(nameof(withdrawal));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var broken = _reliances.Broken.Select(static one => one.Method).ToArray();
        var again = broken.Any(_reliances.Contradicted.Contains);
        _reliances.Contradicted.UnionWith(broken);
        var without = again ? ImmutableDictionary<string, CilMethodBody>.Empty : _cut.Reduce(program, roots);
        return without.IsEmpty ? _withdrawal.Reduce(program, roots) : without;
    }
}
