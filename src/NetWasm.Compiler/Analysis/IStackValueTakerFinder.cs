// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IStackValueTakerFinder
{
    // The instruction in the producer's block that pops the value it pushed, alone or with others, as a call does its
    // arguments; or null when something reads it first or an instruction is not followed. Instructions at the offsets in
    // entries start blocks. A value the producer pushed beneath others it pushed, as dup's first copy, has those above it.
    StackValueTaker? Find(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer, int above = 0);
}
