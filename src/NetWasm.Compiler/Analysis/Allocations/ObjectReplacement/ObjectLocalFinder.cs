// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// Each local's copies are followed once.
internal sealed class ObjectLocalFinder(IObjectCopyReader copies) : IObjectLocalFinder
{
    private readonly IObjectCopyReader _copies = copies ?? throw new ArgumentNullException(nameof(copies));

    public IReadOnlySet<int> Find(ObjectReplacementMethod method, IReadOnlyList<ReplaceableAllocation> allocations)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(allocations);
        var locals = allocations.Select(static allocation => allocation.Local).ToHashSet();
        var pending = new Stack<int>(locals);
        while (pending.TryPop(out var source))
        {
            // A copy stores right after its load.
            foreach (var target in method.Accesses.Of(source).Where(load => _copies.Read(method, load + 1) == source)
                .Select(load => ((CilOperand.Index)method.Body.Instructions[load + 1].Operand).Value).Where(locals.Add))
            {
                pending.Push(target);
            }
        }

        return locals;
    }
}
