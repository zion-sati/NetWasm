// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IInvokedMethodReader
{
    // The methods delegates bind to and member execution invokes, which may receive any object.
    IEnumerable<MethodInstanceModel> Read(ReachableProgram program);
}
