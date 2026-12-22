// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal interface IElementwiseHazardFinder
{
    // The pairs of arrays the vector loop needs to be different objects, or null
    // when the same array is written at one offset and accessed at another.
    List<(CilInstruction, CilInstruction)>? Find(List<Store> stores);
}
