// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

// Inlining gives each call's receiver and arguments locals of their own, so a loop whose test was a call, such as an
// enumerator's MoveNext, copies the same object into the same local at the start of every test. The test's first
// instructions run before anything else in the loop on every way into it, up to a branch or a landing: a local stored
// there, nowhere else in the loop and not read before, holds the copy wherever else the loop reads it. Only references
// count, as only through them does a loop read memory. A pinned local keeps its object in place, which no load shows.
internal sealed class LoopSlotCopyFinder(ISlotDeclaredTypeReader types) : ILoopSlotCopyFinder
{
    private readonly ISlotDeclaredTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));

    public IReadOnlyDictionary<int, Slot> Find(CilMethodBody body, MethodBranchLayout layout, RoslynLoop loop, IReadOnlySet<Slot> exposed)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(exposed);
        var found = new Dictionary<int, Slot>();
        var copies = FirstCopies(body, layout, loop, exposed);
        if (copies.Count == 0) return found;

        var stores = new Dictionary<Slot, int>();
        for (var index = loop.Jump + 1; index <= loop.End; index++)
        {
            if (Stored(body.Instructions[index]) is { } slot) stores[slot] = stores.GetValueOrDefault(slot) + 1;
        }
        // In the order of the test, so a copy of a copy is read as the slot the first copy came from.
        foreach (var (local, copied) in copies)
        {
            var source = copied.IsArgument ? copied : found.GetValueOrDefault(copied.Index, copied);
            if (stores[(false, local)] == 1 && !stores.ContainsKey(source)) found.Add(local, source);
        }
        return found;
    }

    // The references the test's first instructions copy to a local none of them read before, in their order.
    private List<(int Local, Slot Source)> FirstCopies(CilMethodBody body, MethodBranchLayout layout, RoslynLoop loop, IReadOnlySet<Slot> exposed)
    {
        var copies = new List<(int Local, Slot Source)>();
        var read = new HashSet<int>();
        Slot? loaded = null;
        for (var index = loop.Condition; index < loop.End; index++)
        {
            if (layout.Targets[index] >= 0 || layout.Blocks[index] != layout.Blocks[loop.Jump] ||
                index > loop.Condition && layout.Landings.Contains(body.Instructions[index].Offset))
            {
                break;
            }
            if (loaded is { } source && Stored(body.Instructions[index]) is (false, var local) && !read.Contains(local) &&
                !body.PinnedLocals.Contains(local) && !exposed.Contains(source) && !exposed.Contains((false, local)) &&
                _types.Read(body, source) is { StackKind: CliValueKind.ManagedReference or CliValueKind.ManagedAddress } type &&
                type == _types.Read(body, (false, local)))
            {
                copies.Add((local, source));
            }
            loaded = Loaded(body.Instructions[index]);
            if (loaded is (false, var reading)) read.Add(reading);
        }
        return copies;
    }

    private static Slot? Loaded(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => (false, local),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => (true, argument),
        _ => null,
    };

    private static Slot? Stored(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } => (false, local),
        { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index { Value: var argument } } => (true, argument),
        _ => null,
    };
}
