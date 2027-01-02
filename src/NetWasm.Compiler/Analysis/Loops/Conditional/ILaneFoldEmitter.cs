// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface ILaneFoldEmitter
{
    // The code of a fold of the lanes whose bits are set in the vector local mask, or of all when it is below 0. code gets its new
    // locals only.
    LaneFoldCode Emit(ElementwiseVectorCode code, GuardedFold fold, int mask);
}
