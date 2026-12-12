// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IMethodBodyValueOriginAnalysis
{
    // Where the values on a body's evaluation stacks come from and go to, across its joins, for a pass that holds only
    // the body and its entry stacks.
    StackValueOrigins Analyze(CilMethodBody body);
}
