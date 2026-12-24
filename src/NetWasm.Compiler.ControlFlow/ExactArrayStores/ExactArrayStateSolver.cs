// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

// Inlined bodies keep the array on the stack across their branches, so the state follows control flow: a slot is exact
// where it is on every path in.
public sealed class ExactArrayStateSolver(IInstructionSuccessorFinder successors, IExactSlotTransfer transfer) :
    IExactArrayStateSolver
{
    private readonly IInstructionSuccessorFinder _successors = successors ?? throw new ArgumentNullException(nameof(successors));
    private readonly IExactSlotTransfer _transfer = transfer ?? throw new ArgumentNullException(nameof(transfer));

    public bool[]?[] Solve(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType)
    {
        ArgumentNullException.ThrowIfNull(instructionEntryStacks);
        ArgumentNullException.ThrowIfNull(argumentType);
        var states = new bool[]?[instructions.Length];
        var indexes = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++)
        {
            indexes[instructions[index].Offset] = index;
        }
        var sealedClasses = new Dictionary<CliTypeIdentity, bool>();
        var pending = new Stack<int>();
        states[0] = [];
        pending.Push(0);
        while (pending.TryPop(out var index))
        {
            var instruction = instructions[index];
            var successors = _successors.Find(instruction, index, indexes, instructions.Length);
            if (successors.Count == 0 ||
                !instructionEntryStacks.TryGetValue(instructions[successors[0]].Offset, out var next))
            {
                continue;
            }
            var exact = new List<bool>(states[index]!);
            _transfer.Transfer(instruction, exact, next.Length, localSignatureTypes, argumentType, sealedClasses);
            foreach (var successor in successors)
            {
                if (!instructionEntryStacks.TryGetValue(instructions[successor].Offset, out var stack) ||
                    stack.Length != exact.Count)
                {
                    continue;
                }
                if (states[successor] is not { } current)
                {
                    states[successor] = [.. exact];
                    pending.Push(successor);
                    continue;
                }
                var changed = false;
                for (var slot = 0; slot < current.Length; slot++)
                {
                    if (current[slot] && !exact[slot])
                    {
                        current[slot] = false;
                        changed = true;
                    }
                }
                if (changed)
                {
                    pending.Push(successor);
                }
            }
        }
        return states;
    }
}
