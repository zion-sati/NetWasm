// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ProtectedCallees;

using static ObjectReplacementFixtures;

public sealed class PlannedCallInliningResolverTests
{
    private readonly Resolver _planned = new();
    private readonly Resolver _others = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APlannedCallHasRulesOfItsOwn(bool planned)
    {
        var request = new ManagedInliningRequest(Constructor(1), new(0, 1, CilOperation.Call, new CilOperand.None())) { Planned = planned };

        Assert.Null(new PlannedCallInliningResolver(_planned, _others).Resolve(request));
        Assert.Equal(planned ? [request] : [], _planned.Requests);
        Assert.Equal(planned ? [] : [request], _others.Requests);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new PlannedCallInliningResolver(null!, _others));
        Assert.Throws<ArgumentNullException>(() => new PlannedCallInliningResolver(_planned, null!));
        Assert.Throws<ArgumentNullException>(() => new PlannedCallInliningResolver(_planned, _others).Resolve(null!));
    }

    private sealed class Resolver : IManagedInliningResolver
    {
        public List<ManagedInliningRequest> Requests { get; } = [];

        public ManagedInliningPlan? Resolve(ManagedInliningRequest request)
        {
            Requests.Add(request);
            return null;
        }
    }
}
