// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal interface IDerivedSumReader
{
    // A local the body's first block stores a `start + index` sum in, once an iteration: that block runs before every
    // other block of the body, so the sum lasts through the iteration, as `var at = start + index;` keeps it for each
    // of a statement's span reads, whose checks end blocks. A local the loop also stores elsewhere is no such sum.
    DerivedSums Read(ValidatedControlFlowGraph controlFlow, ArrayLoopInduction loop, IReadOnlyDictionary<int, int> stores);
}
