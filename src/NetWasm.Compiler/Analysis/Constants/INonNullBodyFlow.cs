// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface INonNullBodyFlow
{
    // What a method's body, as rewritten so far, says of its references that are not null.
    NonNullFlow Solve(CilMethodBody body, MethodInstanceModel method);
}
