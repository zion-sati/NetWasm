// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A read that cannot throw has no effect later code can see: a field read from a value, and a field read, a field's
// address or an array's length through an object reference the body's null check proof (IObjectNullCheckPlanner) finds
// non-null there (an access through a managed pointer keeps its effect, as that proof is not about it). Dead values then drops one nothing reads, as LLVM drops a load it knows cannot trap: the target of a
// delegate whose inlined static lambda never reads its `this`, the length of an array a caller tested before. A volatile
// or unaligned prefix keeps the access it marks, as the prefix, an instruction of its own, stays. Anything else is the
// inner classifier's.
internal sealed class NonThrowingReadEffectClassifier(IInstructionEffectClassifier inner, ImmutableHashSet<int> nonNull)
    : IInstructionEffectClassifier
{
    private readonly IInstructionEffectClassifier _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly ImmutableHashSet<int> _nonNull = nonNull ?? throw new ArgumentNullException(nameof(nonNull));

    public InstructionEffect Classify(ImmutableArray<CilInstruction> instructions, StackDictionary entryStacks, int index, int blockStart)
    {
        ArgumentNullException.ThrowIfNull(entryStacks);
        var instruction = instructions[index];
        var read = instruction.Operation is CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.LoadArrayLength &&
            !(index > blockStart && instructions[index - 1].Operation is CilOperation.Volatile or CilOperation.Unaligned) &&
            entryStacks[instruction.Offset][^1] switch
            {
                CliValueKind.ManagedReference => _nonNull.Contains(instruction.Offset),
                CliValueKind.ValueType => instruction.Operation == CilOperation.LoadField,
                _ => false,
            };
        return read ? InstructionEffect.None : _inner.Classify(instructions, entryStacks, index, blockStart);
    }
}
