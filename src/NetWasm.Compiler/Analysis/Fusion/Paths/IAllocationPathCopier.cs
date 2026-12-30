// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal interface IAllocationPathCopier
{
    // The body with a path of its own for the object, from where it meets another value to where it is used last, or null
    // where that is too far.
    CilMethodBody? Copy(ValidatedControlFlowGraph validated, JoinedAllocation allocation);
}
