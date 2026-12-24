// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

public sealed record ValidatedControlFlowGraph(
    ControlFlowGraph Graph,
    StackDictionary EntryStacks,
    StackDictionary InstructionEntryStacks)
{
    // The deepest evaluation stack any instruction leaves.
    public int MaximumStackDepth { get; init; }

    // Each block's stack after its last instruction, before it meets its successors' other predecessors: a native int
    // that a join takes as a managed pointer (StackMerger) is still a native int here.
    public StackDictionary ExitStacks { get; init; } =
        StackDictionary.Empty;

    // Where a value met a slot of the other of int32 and native int, which ECMA-335 III.1.6 lets
    // an argument, a store to a local, argument or field, or a return coerce implicitly.
    public ImmutableArray<ImplicitCoercion> ImplicitCoercions { get; init; } = [];
}

// The value at a stack index (from the bottom of the instruction's entry stack) coerced from
// one kind to the other as the instruction consumes it.
public sealed record ImplicitCoercion(int Offset, int StackIndex, CliValueKind From, CliValueKind To);
