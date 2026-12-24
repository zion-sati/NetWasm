// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// The value is taken in the block that pushed it, so the walk of each block follows the positions that hold one: an
// instruction that takes a position frees it, and a dup copies what the position never held to the next one. An
// instruction whose stack effect is not known ends them all. A call is such an instruction: it takes the value from its
// lanes, and CallArgumentLaneFinder reads the value's reference fields there.
internal sealed class UnwrittenStackValueFinder : IUnwrittenStackValueFinder
{
    public ImmutableHashSet<(int Offset, int Position)> Find(StructuredMethod method, ImmutableHashSet<int> pushes)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(pushes);
        if (pushes.IsEmpty) return [];
        var unwritten = ImmutableHashSet.CreateBuilder<(int, int)>();
        var held = new HashSet<int>();
        foreach (var block in method.Blocks.Values)
        {
            held.Clear();
            var pushed = false;
            foreach (var instruction in block.Instructions)
            {
                if (!method.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack)) break;
                if (pushed) held.Add(stack.Length - 1);
                var effect = CilStackEffects.Of(instruction);
                if (effect is null) held.Clear();
                unwritten.UnionWith(held.Select(position => (instruction.Offset, position)));
                var below = stack.Length - (effect?.Pops ?? 0);
                var copied = instruction.Operation == CilOperation.Duplicate && held.Contains(below);
                held.RemoveWhere(position => position >= below);
                if (copied) held.UnionWith([below, below + 1]);
                pushed = pushes.Contains(instruction.Offset);
            }
        }
        return unwritten.ToImmutable();
    }
}
