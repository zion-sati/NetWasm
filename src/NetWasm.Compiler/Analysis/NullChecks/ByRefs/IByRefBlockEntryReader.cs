// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface IByRefBlockEntryReader
{
    // What the block starts knowing, given what each block planned before it ended with.
    ByRefBlockState Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlyDictionary<int, ByRefBlockExit> exits);
}
