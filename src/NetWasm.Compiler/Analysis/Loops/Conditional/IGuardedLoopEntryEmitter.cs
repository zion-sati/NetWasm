// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IGuardedLoopEntryEmitter
{
    // Branches to failure unless the loop runs a vector's worth of iterations or more and every element all of them read
    // lies in its array or span.
    void Emit(ElementwiseVectorCode code, ConditionalLoop loop, GuardedBody body, CilOperand.BranchTarget failure);
}
