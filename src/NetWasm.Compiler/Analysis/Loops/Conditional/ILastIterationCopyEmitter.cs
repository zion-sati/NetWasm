// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface ILastIterationCopyEmitter
{
    // Stores each local's copy as the iteration before the counter's made it. Its element is in bounds and not at address 0.
    void Emit(ElementwiseVectorCode code, GuardedBody body);
}
