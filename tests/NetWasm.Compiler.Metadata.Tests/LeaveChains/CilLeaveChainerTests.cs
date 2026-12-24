// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class CilLeaveChainerTests
{
    private readonly FakePlanner _planner = new();
    private readonly FakeAssembler _assembler = new();

    [Fact]
    public void AssemblesTheBodyThePlanChains()
    {
        _planner.Result = NestedPlan();

        var body = new CilLeaveChainer(_planner, _assembler).Chain(Nested, NestedRegions);

        Assert.Same(_assembler.Body, body);
        Assert.Equal([(Nested, NestedRegions)], _planner.Asked);
        Assert.Equal([(Nested, NestedRegions, _planner.Result)], _assembler.Asked);
    }

    [Fact]
    public void LeavesABodyWithNothingToChainAsItIs()
    {
        var body = new CilLeaveChainer(_planner, _assembler).Chain(Nested, NestedRegions);

        Assert.False(body.Changed);
        Assert.Equal(Nested, body.Instructions);
        Assert.Equal(NestedRegions, body.ExceptionRegions);
        Assert.Empty(_assembler.Asked);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new CilLeaveChainer(null!, _assembler));
        Assert.Throws<ArgumentNullException>(() => new CilLeaveChainer(_planner, null!));
    }

    private sealed class FakePlanner : ILeaveChainPlanner
    {
        public ChainPlan? Result { get; set; }

        public List<(ImmutableArray<CilInstruction> Instructions, ImmutableArray<CilExceptionRegion> Regions)> Asked { get; } = [];

        public ChainPlan? Plan(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions)
        {
            Asked.Add((instructions, regions));
            return Result;
        }
    }

    private sealed class FakeAssembler : IChainedLeaveBodyAssembler
    {
        public ChainedLeaveBody Body { get; } = new([At(0, CilOperation.Return)], [], true);

        public List<(ImmutableArray<CilInstruction> Instructions, ImmutableArray<CilExceptionRegion> Regions, ChainPlan Plan)> Asked { get; } = [];

        public ChainedLeaveBody Assemble(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions, ChainPlan plan)
        {
            Asked.Add((instructions, regions, plan));
            return Body;
        }
    }
}
