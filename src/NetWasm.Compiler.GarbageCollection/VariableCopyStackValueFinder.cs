// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

// Follows each block's evaluation stack from its start, where nothing is known, as NullStackValueFinder does: ldloc
// and ldarg push a copy of their variable, dup copies what it duplicates, and stloc or starg of a variable leaves no
// copy of it on the stack. A variable whose address the method takes can change through that address without a
// store, so nothing copies it. After an instruction whose effect only the method it names decides, or wherever the
// followed depth is not the instruction's own, nothing on the stack is known.
public sealed class VariableCopyStackValueFinder : IVariableCopyStackValueFinder
{
    public ImmutableDictionary<int, ImmutableDictionary<int, RootSource>> Find(ManagedMethodBody method, IReadOnlySet<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(offsets);
        var found = ImmutableDictionary.CreateBuilder<int, ImmutableDictionary<int, RootSource>>();
        if (offsets.Count == 0) return found.ToImmutable();
        var addressed = new HashSet<RootSource>();
        foreach (var instruction in method.Body.Instructions)
        {
            if (instruction.Operation is CilOperation.LoadLocalAddress) addressed.Add(Local(instruction));
            if (instruction.Operation is CilOperation.LoadArgumentAddress) addressed.Add(Argument(instruction));
        }
        var stack = new List<RootSource?>();
        foreach (var block in method.ControlFlow.Graph.Blocks)
        {
            stack.Clear();
            foreach (var instruction in block.Instructions)
            {
                if (!method.ControlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var at)) break;
                if (stack.Count != at.Length) Forget(stack, at.Length);
                if (offsets.Contains(instruction.Offset) && Copies(stack) is { Count: > 0 } copies)
                {
                    found[instruction.Offset] = copies;
                }
                if (!Follow(instruction, stack, addressed)) stack.Clear();
            }
        }
        return found.ToImmutable();
    }

    // Applies the instruction to the stack; false when its operation alone does not decide what it pops and pushes.
    private static bool Follow(CilInstruction instruction, List<RootSource?> stack, HashSet<RootSource> addressed)
    {
        switch (instruction.Operation)
        {
            case CilOperation.LoadLocal:
                stack.Add(Copy(Local(instruction), addressed));
                return true;
            case CilOperation.LoadArgument:
                stack.Add(Copy(Argument(instruction), addressed));
                return true;
            case CilOperation.Duplicate when stack.Count != 0:
                stack.Add(stack[^1]);
                return true;
            case CilOperation.StoreLocal or CilOperation.StoreArgument when stack.Count != 0:
                var stored = instruction.Operation == CilOperation.StoreLocal ? Local(instruction) : Argument(instruction);
                stack.RemoveAt(stack.Count - 1);
                for (var slot = 0; slot < stack.Count; slot++)
                {
                    if (stack[slot] == stored) stack[slot] = null;
                }
                return true;
        }
        if (CilStackEffects.Of(instruction) is not { } effect || effect.Pops > stack.Count) return false;
        stack.RemoveRange(stack.Count - effect.Pops, effect.Pops);
        for (var push = 0; push < effect.Pushes; push++) stack.Add(null);
        return true;
    }

    private static RootSource? Copy(RootSource variable, HashSet<RootSource> addressed) =>
        addressed.Contains(variable) ? null : variable;

    private static RootSource Local(CilInstruction instruction) =>
        new(RootSourceKind.Local, ((CilOperand.Index)instruction.Operand).Value);

    private static RootSource Argument(CilInstruction instruction) =>
        new(RootSourceKind.Argument, ((CilOperand.Index)instruction.Operand).Value);

    private static ImmutableDictionary<int, RootSource> Copies(List<RootSource?> stack)
    {
        var copies = ImmutableDictionary.CreateBuilder<int, RootSource>();
        for (var slot = 0; slot < stack.Count; slot++)
        {
            if (stack[slot] is { } variable) copies.Add(slot, variable);
        }
        return copies.ToImmutable();
    }

    private static void Forget(List<RootSource?> stack, int depth)
    {
        stack.Clear();
        for (var slot = 0; slot < depth; slot++) stack.Add(null);
    }
}
