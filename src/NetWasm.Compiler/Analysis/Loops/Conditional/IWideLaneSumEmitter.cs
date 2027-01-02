// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IWideLaneSumEmitter
{
    // The code of a sum of the vector local lanes, sign extended. code gets its new locals only.
    WideLaneSum Emit(ElementwiseVectorCode code, int lanes);
}
