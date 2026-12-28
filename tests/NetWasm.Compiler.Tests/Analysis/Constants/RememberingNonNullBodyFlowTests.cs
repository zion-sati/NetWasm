// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

public sealed class RememberingNonNullBodyFlowTests
{
    private static readonly MethodInstanceModel Asked = Method(1, returns: Void, parameters: [Object]);
    private readonly CountedFlow _flow = new();
    private readonly RememberingNonNullBodyFlow _remembering;

    public RememberingNonNullBodyFlowTests() => _remembering = new(_flow, new RecentResults<CilMethodBody, NonNullFlow>());

    [Fact]
    public void ABodyAskedOfAgainIsSolvedOnce()
    {
        var body = Body(Asked, [Ret()]).Body;
        var first = _remembering.Solve(body, Asked);

        Assert.Same(first, _remembering.Solve(body, Asked));
        Assert.NotSame(first, _remembering.Solve(Body(Asked, [Ret()]).Body, Asked));
        Assert.Equal(2, _flow.Solved.Count);
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        Assert.Throws<ArgumentNullException>("flow", () => new RememberingNonNullBodyFlow(null!, new RecentResults<CilMethodBody, NonNullFlow>()));
        Assert.Throws<ArgumentNullException>("recent", () => new RememberingNonNullBodyFlow(_flow, null!));
        Assert.Throws<ArgumentNullException>(() => _remembering.Solve(null!, Asked));
    }

    private sealed class CountedFlow : INonNullBodyFlow
    {
        internal List<MethodInstanceModel> Solved { get; } = [];

        public NonNullFlow Solve(CilMethodBody body, MethodInstanceModel method)
        {
            Solved.Add(method);
            return new([], null!, null);
        }
    }
}
