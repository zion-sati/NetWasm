// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IStructComparisonCallReader
{
    // The methods that an answer calls where it is the comparison of a struct's fields, which has no function and no body that names
    // them. Null for any other answer.
    IReadOnlyList<MethodInstanceModel>? Read(DispatchTargetModel answer);
}
