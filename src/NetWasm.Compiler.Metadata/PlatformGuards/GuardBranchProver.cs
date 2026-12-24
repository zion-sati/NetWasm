// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Emit;

namespace NetWasm.Compiler.Metadata.PlatformGuards;

internal sealed class GuardBranchProver : IGuardBranchProver
{
    // Follows the false value from the call along the one path that reaches each next instruction, through Boolean
    // tests, locals, negation and unconditional branches, and proves each conditional branch it decides. It stops at
    // an instruction another live path also reaches, one it does not follow, or one it has seen. Every instruction it
    // follows is live, and the first Live, before any proof, found each live instruction's targets instructions.
    public void Prove(ImmutableArray<RawCilInstruction> raw, int start, byte[] bytes,
        IReadOnlyDictionary<int, HashSet<int>> predecessors, IDictionary<int, int> branches)
    {
        var byOffset = raw.Select((instruction, index) => (instruction.Offset, Index: index))
            .ToDictionary(item => item.Offset, item => item.Index);
        var stack = new Stack<int>();
        var locals = new Dictionary<int, int>();
        var seen = new HashSet<int>();
        stack.Push(0);
        var from = raw[start].Offset;
        for (var index = start + 1; index < raw.Length;)
        {
            var instruction = raw[index];
            if (!seen.Add(instruction.Offset) || !predecessors.TryGetValue(instruction.Offset, out var into) ||
                into.Count != 1 || !into.Contains(from))
                return;
            var code = instruction.OpCode;
            var name = code.Name!;
            var next = index + 1;
            if (code == OpCodes.Nop) { }
            else if (code == OpCodes.Ldc_I4_0 || code == OpCodes.Ldc_I4_1)
                stack.Push(code == OpCodes.Ldc_I4_0 ? 0 : 1);
            else if (name is "stloc" || name.StartsWith("stloc.", StringComparison.Ordinal))
            {
                if (stack.Count == 0) return;
                locals[LocalIndex(instruction, bytes)] = stack.Pop();
            }
            else if (name is "ldloc" || name.StartsWith("ldloc.", StringComparison.Ordinal))
            {
                if (!locals.TryGetValue(LocalIndex(instruction, bytes), out var value)) return;
                stack.Push(value);
            }
            else if (code == OpCodes.Ceq)
            {
                if (stack.Count < 2) return;
                var right = stack.Pop();
                stack.Push(stack.Pop() == right ? 1 : 0);
            }
            else if (code == OpCodes.Br || code == OpCodes.Br_S)
            {
                next = byOffset[instruction.BranchTargets.Single()];
            }
            else if (code == OpCodes.Brtrue || code == OpCodes.Brtrue_S || code == OpCodes.Brfalse || code == OpCodes.Brfalse_S)
            {
                if (stack.Count == 0 || index + 1 == raw.Length) return;
                var isTrue = stack.Pop() != 0;
                var onTrue = code == OpCodes.Brtrue || code == OpCodes.Brtrue_S;
                var selected = isTrue == onTrue ? instruction.BranchTargets.Single() : raw[index + 1].Offset;
                next = byOffset[selected];
                branches[instruction.Offset] = selected;
            }
            else return;
            from = instruction.Offset;
            index = next;
        }
    }

    private static int LocalIndex(RawCilInstruction instruction, byte[] bytes)
    {
        var name = instruction.OpCode.Name!;
        if (name[^1] is >= '0' and <= '3') return name[^1] - '0';
        var offset = instruction.Offset + instruction.OpCode.Size;
        return instruction.OpCode.OperandType == OperandType.ShortInlineVar
            ? bytes[offset] : BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset));
    }
}
