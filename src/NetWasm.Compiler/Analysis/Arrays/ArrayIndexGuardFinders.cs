// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

// The guards of every finder. A block ends in one branch, which one of them reads at most.
internal sealed class ArrayIndexGuardFinders(IReadOnlyList<IArrayIndexGuardFinder> finders) : IArrayIndexGuardFinder
{
    private readonly IReadOnlyList<IArrayIndexGuardFinder> _finders = finders ?? throw new ArgumentNullException(nameof(finders));

    public IReadOnlyDictionary<int, ArrayIndexGuard> Find(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> reached)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(reached);
        var found = new Dictionary<int, ArrayIndexGuard>();
        foreach (var finder in _finders)
        {
            foreach (var (block, guard) in finder.Find(controlFlow, reached)) found.Add(block, guard);
        }
        return found;
    }
}
