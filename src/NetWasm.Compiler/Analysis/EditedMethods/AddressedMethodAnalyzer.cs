// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>
/// An intrinsic that only a delegate or a pointer calls has the body that forwards to it, as in a full compile. The one in its
/// assembly, if it has any, is never what it does.
/// </summary>
internal sealed class AddressedMethodAnalyzer(IReachableMethodAnalyzer inner, IIntrinsicAddressBodyPlanner bodies) : IReachableMethodAnalyzer
{
    private readonly IReachableMethodAnalyzer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IIntrinsicAddressBodyPlanner _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public ReachableMethodAnalysis Analyze(ReachableMethodRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _inner.Analyze(request.RewrittenBody is null && _bodies.Plan(request.Method) is { } forwarding ? request with { RewrittenBody = forwarding.RewrittenBody } : request);
    }
}
