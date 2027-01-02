// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;

namespace NetWasm.Compiler.Analysis.StructComparisons;

internal interface IComparedFieldMethodReader
{
    // The methods that the struct's comparison calls for the fields that answer for themselves.
    IEnumerable<MethodInstanceModel> Read(CliTypeIdentity type, StructComparison comparison);
}
