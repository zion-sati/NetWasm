// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IBlockFreshnessReader
{
    // What the block starts from, as a state of its own, or null when nothing has reached it yet.
    int[]? Read(CilMethodBody body, ObjectFreshnessStates states, BasicBlock block);
}
