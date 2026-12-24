// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Reads the floating constant an instruction pushes, if it pushes one.
internal interface IFloatingConstantReader
{
    // The value an ldc.r4 or ldc.r8 pushes, or the one a float32 or float64 local or argument load reads on every path
    // (the flow's facts); null for anything else.
    double? Read(CilInstruction instruction, ConstantValueFacts facts);
}
