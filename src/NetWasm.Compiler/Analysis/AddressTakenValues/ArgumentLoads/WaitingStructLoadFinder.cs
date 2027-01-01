// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;

// A call ends with pushes of what is at hand, as of the last argument. The arguments under those are computed before, so a
// struct among them that is loaded whole can be loaded ahead of the pushes, from the last one down to the first that cannot.
// A call that was inlined has a store into each parameter's local in its place, the last one's first.
internal sealed class WaitingStructLoadFinder(
    INonFallthroughEntryFinder entries, IMovableStructLoadFinder structs, ILastPushFinder pushes) : IWaitingStructLoadFinder
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IMovableStructLoadFinder _structs = structs ?? throw new ArgumentNullException(nameof(structs));
    private readonly ILastPushFinder _pushes = pushes ?? throw new ArgumentNullException(nameof(pushes));

    public ImmutableArray<MovedLoad> Find(AddressedBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var movable = _structs.Find(body);
        if (movable.IsEmpty) return [];
        var instructions = body.Body.Instructions;
        var entries = _entries.Find(body.Body);
        var moved = ImmutableArray.CreateBuilder<MovedLoad>();
        for (var taker = 0; taker < instructions.Length; taker++)
        {
            if (Taken(instructions[taker]) is not { } arguments ||
                !body.Validated.InstructionEntryStacks.TryGetValue(instructions[taker].Offset, out var stack))
            {
                continue;
            }
            var (start, pushed) = _pushes.Find(instructions, entries, taker, arguments);
            var found = new Stack<MovedLoad>();
            for (var slot = stack.Length - pushed - 1; slot >= stack.Length - arguments; slot--)
            {
                if (body.Origins.SoleProducer(taker, slot) is not { } load || !movable.Contains(load)) break;
                found.Push(new(load, start));
            }
            moved.AddRange(found);
        }
        return moved.ToImmutable();
    }

    // How many values an instruction takes that can take a waiting struct.
    private static int? Taken(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var callee } } =>
            callee.CallStackEffect(instruction.Operation).Pops,
        { Operation: CilOperation.StoreLocal or CilOperation.StoreArgument } => 1,
        _ => null,
    };
}
