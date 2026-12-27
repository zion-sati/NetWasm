// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IStackValueConsumerFinder
{
    // The instruction in the producer's block that pops the value it pushed,
    // or null when something reads it first or an instruction is not followed.
    // Instructions at the offsets in entries start blocks. A value the producer
    // pushed beneath others it pushed, as dup's first copy, has those above it.
    int? Find(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer, int above = 0);
}

// The taker that pops nothing beneath the value.
internal sealed class StackValueConsumerFinder(IStackValueTakerFinder takers) : IStackValueConsumerFinder
{
    private readonly IStackValueTakerFinder _takers = takers ?? throw new ArgumentNullException(nameof(takers));

    public int? Find(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer, int above = 0) =>
        _takers.Find(instructions, entries, producer, above) is { Beneath: 0, Index: var consumer } ? consumer : null;
}
