// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A dup of a loaded local or argument loads it again, so each copy has a load of its own to follow. The value may have been
// waiting on the stack: `new Source { First = a, Second = b }` sets each field through a dup of the one object. The variable
// must still hold what was loaded, so nothing may store to it meanwhile, and one whose address is taken counts only right
// after its load.
internal sealed class DuplicatedLoadRewriter(
    INonFallthroughEntryFinder entries,
    IStackEffectResolver effects,
    IAddressTakenVariableFinder addressTaken) : IMethodRewriteRule
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Duplicate)) return body;
        var entered = _entries.Find(body);
        var addressed = _addressTaken.Find(body.Instructions);
        var instructions = body.Instructions.ToBuilder();
        // The values on top of the stack that the block pushed, the last on top: the load each came from, if one did.
        var pushed = new List<PushedLoad?>();
        var stores = new Dictionary<(bool Argument, int Index), int>();
        var changed = false;
        for (var index = 0; index < instructions.Count; index++)
        {
            var instruction = instructions[index];
            if (entered.Contains(instruction.Offset)) pushed.Clear();
            if (instruction.Operation == CilOperation.Duplicate && pushed is [.., { } load] &&
                load.Stores == stores.GetValueOrDefault(load.Variable) && (load.Index == index - 1 || !addressed.Contains(load.Variable)))
            {
                var source = instructions[load.Index];
                instructions[index] = instruction with { Operation = source.Operation, Operand = source.Operand };
                pushed.Add(load with { Index = index });
                changed = true;
                continue;
            }
            if (_effects.Resolve(instruction) is not var (pops, pushes))
            {
                pushed.Clear();
                continue;
            }
            // A dup leaves the value it copies where it is.
            if (instruction.Operation != CilOperation.Duplicate) pushed.RemoveRange(Math.Max(0, pushed.Count - pops), Math.Min(pops, pushed.Count));
            else pushes = 1;
            var variable = Variable(instruction);
            for (var push = 0; push < pushes; push++)
            {
                pushed.Add(variable is { } loaded ? new(index, loaded, stores.GetValueOrDefault(loaded)) : null);
            }
            if (instruction is { Operation: CilOperation.StoreLocal or CilOperation.StoreArgument, Operand: CilOperand.Index { Value: var stored } })
            {
                var slot = (instruction.Operation == CilOperation.StoreArgument, stored);
                stores[slot] = stores.GetValueOrDefault(slot) + 1;
            }
        }
        return changed ? body with { Instructions = instructions.MoveToImmutable() } : body;
    }

    private static (bool Argument, int Index)? Variable(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var index } }
            ? (instruction.Operation == CilOperation.LoadArgument, index)
            : null;

    // A load, what it loaded, and how often that had been stored in the code so far.
    private sealed record PushedLoad(int Index, (bool Argument, int Index) Variable, int Stores);
}
