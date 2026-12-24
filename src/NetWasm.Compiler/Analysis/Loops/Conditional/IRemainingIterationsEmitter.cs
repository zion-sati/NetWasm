// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IRemainingIterationsEmitter
{
    // The loop again, from its test at the counter's value, where every element read ahead of the offset readTo is known to be
    // in bounds and not at address 0.
    void Emit(ElementwiseVectorCode code, LoopRepetition loop, int readTo);
}
