// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

// A newobj gives a young object when its constructor cannot collect, newarr always. A young object stored in a local
// stays followed there unless the local's address is taken. An instruction whose stack effect only the method it names
// decides forgets the stack, though not the locals, as it collects nothing.
internal sealed class YoungInstructionFollower(IYoungStackSynchronizer synchronizer) : IYoungInstructionFollower
{
    private readonly IYoungStackSynchronizer _synchronizer = synchronizer ?? throw new ArgumentNullException(nameof(synchronizer));

    public bool Follow(
        CilInstruction instruction,
        List<YoungValue> stack,
        HashSet<int> youngLocals,
        IReadOnlySet<int> exposed,
        SafepointRootMap? map,
        ImmutableArray<CliValueKind> next)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(stack);
        ArgumentNullException.ThrowIfNull(youngLocals);
        ArgumentNullException.ThrowIfNull(exposed);
        switch (instruction.Operation)
        {
            case CilOperation.LoadLocal:
                stack.Add(youngLocals.Contains(((CilOperand.Index)instruction.Operand).Value) ? YoungValue.Young : YoungValue.Other);
                break;
            case CilOperation.LoadNull:
                stack.Add(YoungValue.Null);
                break;
            case CilOperation.StoreLocal when stack.Count != 0:
                var local = ((CilOperand.Index)instruction.Operand).Value;
                if (stack[^1] == YoungValue.Young && !exposed.Contains(local)) youngLocals.Add(local);
                else youngLocals.Remove(local);
                stack.RemoveAt(stack.Count - 1);
                break;
            case CilOperation.Duplicate when stack.Count != 0:
                stack.Add(stack[^1]);
                break;
            case CilOperation.NewArray when stack.Count != 0:
                stack[^1] = YoungValue.Young;
                break;
            case CilOperation.NewObject:
                if (next.IsDefault) return false;
                var pops = stack.Count + 1 - next.Length;
                if (pops < 0 || pops > stack.Count) return _synchronizer.Synchronize(stack, next);
                stack.RemoveRange(stack.Count - pops, pops);
                stack.Add(map is { ConstructorCallRoots.IsDefaultOrEmpty: true } &&
                    next[^1] == CliValueKind.ManagedReference ? YoungValue.Young : YoungValue.Other);
                break;
            default:
                if (CilStackEffects.Of(instruction) is not { } effect || effect.Pops > stack.Count)
                    return _synchronizer.Synchronize(stack, next);
                stack.RemoveRange(stack.Count - effect.Pops, effect.Pops);
                for (var push = 0; push < effect.Pushes; push++) stack.Add(YoungValue.Other);
                break;
        }
        return next.IsDefault || stack.Count == next.Length || _synchronizer.Synchronize(stack, next);
    }
}
