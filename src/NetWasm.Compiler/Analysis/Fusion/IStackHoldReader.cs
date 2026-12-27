// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IStackHoldReader
{
    // Whether the value the producer pushed is still on the stack where its block ends. Instructions at the offsets in
    // entries start blocks.
    bool OutlivesBlock(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer);
}
