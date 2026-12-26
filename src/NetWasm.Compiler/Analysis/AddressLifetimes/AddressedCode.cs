// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

// One block of a method given an address. First: the index in the body of the block's first instruction.
internal sealed record AddressedCode(
    AddressedCallee Of, StackSlotProducers Producers, int First, ImmutableArray<CilInstruction> Block)
{
    public CilMethodBody Body => Producers.Body;

    // The stack before each instruction by offset.
    public IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> Stacks => Producers.Stacks;
}
