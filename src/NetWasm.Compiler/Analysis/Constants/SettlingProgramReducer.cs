// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A reduction that runs every round until it changes nothing, and on no round after that. What later reductions derive from the
// program then holds: none of its changes can follow theirs.
internal sealed class SettlingProgramReducer(IReachableProgramReducer inner) : IReachableProgramReducer
{
    private readonly IReachableProgramReducer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private bool _settled;

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        if (_settled) return ImmutableDictionary<string, CilMethodBody>.Empty;
        var changes = _inner.Reduce(program, roots);
        _settled = changes.IsEmpty;
        return changes;
    }
}
