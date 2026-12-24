// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// The body is read once for its copies between locals, and each local's copies are followed once.
internal sealed class ObjectLocalFinder(IObjectCopyReader copies) : IObjectLocalFinder
{
    private readonly IObjectCopyReader _copies = copies ?? throw new ArgumentNullException(nameof(copies));

    public IReadOnlySet<int> Find(ObjectReplacementMethod method, IReadOnlyList<ReplaceableAllocation> allocations)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(allocations);
        var instructions = method.Body.Instructions;
        var copied = Enumerable.Range(0, instructions.Length)
            .Where(index => instructions[index].Operation == CilOperation.StoreLocal)
            .Select(index => (Source: _copies.Read(method, index), Target: ((CilOperand.Index)instructions[index].Operand).Value))
            .Where(static copy => copy.Source is not null)
            .ToLookup(static copy => copy.Source!.Value, static copy => copy.Target);
        var locals = allocations.Select(static allocation => allocation.Local).ToHashSet();
        var pending = new Stack<int>(locals);
        while (pending.TryPop(out var source))
        {
            foreach (var target in copied[source].Where(locals.Add)) pending.Push(target);
        }
        return locals;
    }
}
