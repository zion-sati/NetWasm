// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IFreshArrayAccessChecker
{
    // An element access whose array is fresh and whose index, an int32 constant, is below its length.
    bool IsInBounds(CilInstruction instruction, List<FreshArrayFact> slots);
}
