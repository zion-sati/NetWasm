// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public interface INullStackValueFinder
{
    // For each of the given instructions, the evaluation stack slots it starts with (counted from the bottom) that hold
    // a null an ldnull pushed or a string literal an ldstr pushed: values the collector never needs to see. A literal is
    // part of the module's static data, outside every collector's heap: marking its address does nothing, and no
    // collector moves an object.
    ImmutableDictionary<int, ImmutableHashSet<int>> Find(ManagedMethodBody method, IReadOnlySet<int> offsets);
}

// Follows each block's evaluation stack from its start, where nothing is known, through the instructions whose stack
// effect their operation decides: ldnull pushes null, ldstr a literal, and dup copies what it duplicates. Every path to
// an instruction in a block runs the block from its start, so a slot one of them filled holds that on all of them. After
// an instruction whose effect only the method it names decides (a call, newobj), or wherever the followed depth is
// not the instruction's own, nothing on the stack is known.
public sealed class NullStackValueFinder : INullStackValueFinder
{
    public ImmutableDictionary<int, ImmutableHashSet<int>> Find(ManagedMethodBody method, IReadOnlySet<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(offsets);
        var found = ImmutableDictionary.CreateBuilder<int, ImmutableHashSet<int>>();
        if (offsets.Count == 0) return found.ToImmutable();
        var stack = new List<bool>();
        foreach (var block in method.ControlFlow.Graph.Blocks)
        {
            stack.Clear();
            foreach (var instruction in block.Instructions)
            {
                if (!method.ControlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var at)) break;
                if (stack.Count != at.Length) Forget(stack, at.Length);
                if (offsets.Contains(instruction.Offset) && Unseen(stack) is { Count: > 0 } unseen)
                {
                    found[instruction.Offset] = unseen;
                }
                if (!Follow(instruction, stack)) stack.Clear();
            }
        }
        return found.ToImmutable();
    }

    // Applies the instruction to the stack; false when its operation alone does not decide what it pops and pushes.
    private static bool Follow(CilInstruction instruction, List<bool> stack)
    {
        switch (instruction.Operation)
        {
            case CilOperation.LoadNull:
            case CilOperation.LoadString:
                stack.Add(true);
                return true;
            case CilOperation.Duplicate when stack.Count != 0:
                stack.Add(stack[^1]);
                return true;
        }
        if (CilStackEffects.Of(instruction) is not { } effect || effect.Pops > stack.Count) return false;
        stack.RemoveRange(stack.Count - effect.Pops, effect.Pops);
        for (var push = 0; push < effect.Pushes; push++) stack.Add(false);
        return true;
    }

    private static ImmutableHashSet<int> Unseen(List<bool> stack)
    {
        var unseen = ImmutableHashSet.CreateBuilder<int>();
        for (var slot = 0; slot < stack.Count; slot++)
        {
            if (stack[slot]) unseen.Add(slot);
        }
        return unseen.ToImmutable();
    }

    private static void Forget(List<bool> stack, int depth)
    {
        stack.Clear();
        for (var slot = 0; slot < depth; slot++) stack.Add(false);
    }
}
