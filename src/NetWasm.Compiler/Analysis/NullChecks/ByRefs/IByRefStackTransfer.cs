// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface IByRefStackTransfer
{
    // Carries the block's stack across the instruction, given the kinds of the stack it starts with and the kind of
    // the value it leaves on top, null where unknown.
    void Transfer(CilInstruction instruction, ImmutableArray<CliValueKind> stack, CliValueKind? pushed, int block,
        ByRefBlockState state, ByRefMethodFacts facts, ByRefEvidence evidence);
}
