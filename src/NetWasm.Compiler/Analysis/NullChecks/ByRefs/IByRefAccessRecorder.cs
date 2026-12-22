// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface IByRefAccessRecorder
{
    // Records whether the block's instruction at the index dereferences only non-null addresses, given the kinds of the
    // stack it starts with, and what the access shows the block of the addresses it went through.
    void Record(BasicBlock block, int index, ImmutableArray<CliValueKind> stack, ByRefBlockState state, ByRefEvidence evidence);
}
