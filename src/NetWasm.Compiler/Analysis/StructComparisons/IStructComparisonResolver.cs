// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;

namespace NetWasm.Compiler.Analysis.StructComparisons;

internal interface IStructComparisonResolver
{
    // What a call of the method asks a struct without an answer of its own: whether its fields are equal, or their hash code. Null for any other method.
    StructComparison? Resolve(MethodInstanceModel method);
}
