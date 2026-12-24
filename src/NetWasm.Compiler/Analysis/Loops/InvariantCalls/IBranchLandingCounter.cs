// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal interface IBranchLandingCounter
{
    // How many instructions before each index a branch lands on. Only a branch lands inside a window: past its first
    // instruction a value of the window is on the stack, and a protected region begins with none, a handler with only
    // its exception.
    int[] Count(ImmutableArray<CilInstruction> instructions);
}
