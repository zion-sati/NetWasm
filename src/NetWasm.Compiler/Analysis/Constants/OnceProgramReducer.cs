// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A reduction that runs on the first program it is given and on no later round's.
internal sealed class OnceProgramReducer(IReachableProgramReducer inner) : IReachableProgramReducer
{
    private readonly IReachableProgramReducer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private bool _ran;

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        if (_ran) return ImmutableDictionary<string, CilMethodBody>.Empty;
        _ran = true;
        return _inner.Reduce(program, roots);
    }
}
