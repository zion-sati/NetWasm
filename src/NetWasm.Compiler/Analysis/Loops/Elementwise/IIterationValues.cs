// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal interface IIterationValues
{
    // Whether each local stands for its value and no more: it holds the value as it is, and nothing reads it before writing
    // it from any of the instructions, by index, that the method goes on at behind the loop's vectors.
    bool Hold(IReadOnlyDictionary<int, ElementwiseNode> values, params int[] resumptions);
}
