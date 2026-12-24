// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class ArrayIndexGuardFinder(IArrayIndexGuardReader guards, IAddressTakenVariableFinder addressTaken) : IArrayIndexGuardFinder
{
    private readonly IArrayIndexGuardReader _guards = guards ?? throw new ArgumentNullException(nameof(guards));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public IReadOnlyDictionary<int, ArrayIndexGuard> Find(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> reached)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(reached);
        // A slot whose address the method takes can change without a store instruction, so it bounds nothing.
        var exposed = _addressTaken.Find([.. reached.SelectMany(static block => block.Instructions)]);
        var found = new Dictionary<int, ArrayIndexGuard>();
        foreach (var block in reached)
        {
            if (_guards.Read(controlFlow, block, exposed) is { } guard) found[block.Index] = guard;
        }
        return found;
    }
}
