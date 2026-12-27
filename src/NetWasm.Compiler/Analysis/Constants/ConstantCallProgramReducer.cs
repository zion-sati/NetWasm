// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Folds constant calls in every reachable body, including the calls that
// inlining exposed after the per-method fold ran. With verifies (the compile's VerifyRoundReuse), a body it does not
// read again is checked to stay as it is.
internal sealed class ConstantCallProgramReducer(IMethodRewriteRule folding, bool verifies = false) : IReachableProgramReducer
{
    private readonly IMethodRewriteRule _folding = folding ?? throw new ArgumentNullException(nameof(folding));

    // The bodies of the last program the rule left as they were: it reads only the body, so it leaves them again.
    private HashSet<CilMethodBody> _left = new(ReferenceEqualityComparer.Instance);

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var result = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        var left = new HashSet<CilMethodBody>(ReferenceEqualityComparer.Instance);
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values).DistinctBy(body => body.Method.CanonicalName))
        {
            var kept = _left.Contains(method.Body);
            var folded = kept && !verifies ? method.Body : _folding.Rewrite(method.Body);
            if (kept && !ReferenceEquals(folded, method.Body))
                throw new InvalidOperationException($"{method.Method.CanonicalName} folds, but an earlier round left it as it is");
            if (ReferenceEquals(folded, method.Body)) left.Add(folded);
            else result.Add(method.Method.CanonicalName, folded);
        }
        _left = left;
        return result.ToImmutable();
    }
}
