// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reductions;

// Composite: several reductions read one program, and their changes are one round's. A change is taken when no reduction
// before it changed the same method; one that is not taken is found again on the next round's program. So only reductions
// that find what is left to do from the program they are given belong here, and whose changes hold in a program that has
// grown. Each round builds the program again, so a large program that needs several of them compiles in fewer builds.
internal sealed class SharedRoundProgramReducer(ImmutableArray<IReachableProgramReducer> reducers) : IReachableProgramReducer
{
    private readonly ImmutableArray<IReachableProgramReducer> _reducers = Required(reducers);

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        var merged = ImmutableDictionary.CreateBuilder<string, CilMethodBody>(StringComparer.Ordinal);
        foreach (var reducer in _reducers)
        {
            foreach (var (method, body) in reducer.Reduce(program, roots)) merged.TryAdd(method, body);
        }
        return merged.ToImmutable();
    }

    private static ImmutableArray<IReachableProgramReducer> Required(ImmutableArray<IReachableProgramReducer> reducers)
    {
        if (reducers.IsDefault) throw new ArgumentNullException(nameof(reducers));
        return reducers.Contains(null!) ? throw new ArgumentException("A reducer is required.", nameof(reducers)) : reducers;
    }
}
