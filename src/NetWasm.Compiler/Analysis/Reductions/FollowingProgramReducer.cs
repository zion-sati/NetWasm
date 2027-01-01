// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reductions;

// A reduction that runs in the rounds where the first one changes nothing.
internal sealed class FollowingProgramReducer(IReachableProgramReducer first, IReachableProgramReducer following) : IReachableProgramReducer
{
    private readonly IReachableProgramReducer _first = first ?? throw new ArgumentNullException(nameof(first));
    private readonly IReachableProgramReducer _following = following ?? throw new ArgumentNullException(nameof(following));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        var changes = _first.Reduce(program, roots);
        return changes.IsEmpty ? _following.Reduce(program, roots) : changes;
    }
}
