// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// Those of objects made without a constructor, or finalized after theirs threw, and their base types.
internal sealed class UnconstructedTypeFinder(IBaseTypeChainReader chains) : IUnconstructedTypeFinder
{
    private readonly IBaseTypeChainReader _chains = chains ?? throw new ArgumentNullException(nameof(chains));

    public IReadOnlySet<EntityKey> Find(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var found = new HashSet<EntityKey>();
        foreach (var type in program.UninitializedObjectTypes.Concat(program.Finalizers.Keys))
        {
            foreach (var key in _chains.Read(type))
            {
                if (!found.Add(key)) break;
            }
        }
        return found;
    }
}
