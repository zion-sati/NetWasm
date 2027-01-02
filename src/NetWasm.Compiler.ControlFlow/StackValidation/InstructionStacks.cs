// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// The stack before each instruction of the blocks reached so far. Blocks follow one another in the body, so the table of
// all of them needs no sorting.
internal sealed class InstructionStacks(ImmutableArray<BasicBlock> blocks)
{
    private readonly ImmutableArray<CliValueKind>[]?[] _stacks = new ImmutableArray<CliValueKind>[]?[blocks.Length];
    private int _count;

    // The block's stacks, one for each of its instructions, to be written each time the block is run.
    internal ImmutableArray<CliValueKind>[] Of(int block)
    {
        if (_stacks[block] is { } known) return known;
        _count += blocks[block].Instructions.Length;
        return _stacks[block] = new ImmutableArray<CliValueKind>[blocks[block].Instructions.Length];
    }

    // The stacks written are shared ones (StackShapes).
    internal StackDictionary ToTable()
    {
        var keys = new int[_count];
        var stacks = new ImmutableArray<CliValueKind>[_count];
        var next = 0;
        for (var block = 0; block < _stacks.Length; block++)
        {
            if (_stacks[block] is not { } known) continue;
            known.CopyTo(stacks, next);
            foreach (var instruction in blocks[block].Instructions) keys[next++] = instruction.Offset;
        }
        return StackDictionary.Ordered(keys, stacks);
    }
}
