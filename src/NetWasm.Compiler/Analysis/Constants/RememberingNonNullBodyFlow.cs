// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Several rules in a row ask what the same body says of its references. A body is one method's.
internal sealed class RememberingNonNullBodyFlow(
    INonNullBodyFlow flow,
    IRecentResults<CilMethodBody, NonNullFlow> recent) : INonNullBodyFlow
{
    private readonly INonNullBodyFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IRecentResults<CilMethodBody, NonNullFlow> _recent = recent ?? throw new ArgumentNullException(nameof(recent));

    public NonNullFlow Solve(CilMethodBody body, MethodInstanceModel method) => _recent.Get(body, asked => _flow.Solve(asked, method));
}
