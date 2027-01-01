// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IInPlaceAnswerCallReader
{
    // The methods that an answer calls where the compiler writes it in the code that calls it, so that it has no function and no body
    // that names them. Null for one that has a function.
    IReadOnlyList<MethodInstanceModel>? Read(DispatchTargetModel answer);
}
