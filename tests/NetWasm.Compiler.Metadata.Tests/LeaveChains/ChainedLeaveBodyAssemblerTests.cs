// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class ChainedLeaveBodyAssemblerTests
{
    private readonly FakePlacer _placer = new();
    private readonly FakeWriter _instructions = new();
    private readonly FakeRemapper _regions = new();

    [Fact]
    public void AssemblesTheInstructionsAndRegionsOverTheSamePlacement()
    {
        var plan = NestedPlan();

        var body = new ChainedLeaveBodyAssembler(_placer, _instructions, _regions).Assemble(Nested, NestedRegions, plan);

        Assert.True(body.Changed);
        Assert.Equal(_instructions.Written, body.Instructions);
        Assert.Equal(_regions.Remapped, body.ExceptionRegions);
        Assert.Equal([(Nested, plan)], _placer.Asked);
        Assert.Equal([(Nested, plan, _placer.Placement)], _instructions.Asked);
        Assert.Equal([(NestedRegions, plan, _placer.Placement)], _regions.Asked);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ChainedLeaveBodyAssembler(null!, _instructions, _regions));
        Assert.Throws<ArgumentNullException>(() => new ChainedLeaveBodyAssembler(_placer, null!, _regions));
        Assert.Throws<ArgumentNullException>(() => new ChainedLeaveBodyAssembler(_placer, _instructions, null!));
    }

    private sealed class FakePlacer : IAddedLeavePlacer
    {
        public LeavePlacement Placement { get; } = NestedPlacement();

        public List<(ImmutableArray<CilInstruction> Instructions, ChainPlan Plan)> Asked { get; } = [];

        public LeavePlacement Place(ImmutableArray<CilInstruction> instructions, ChainPlan plan)
        {
            Asked.Add((instructions, plan));
            return Placement;
        }
    }

    private sealed class FakeWriter : IChainedInstructionWriter
    {
        public ImmutableArray<CilInstruction> Written { get; } = [At(0, CilOperation.Return)];

        public List<(ImmutableArray<CilInstruction> Instructions, ChainPlan Plan, LeavePlacement Placement)> Asked { get; } = [];

        public ImmutableArray<CilInstruction> Write(ImmutableArray<CilInstruction> instructions, ChainPlan plan, LeavePlacement placement)
        {
            Asked.Add((instructions, plan, placement));
            return Written;
        }
    }

    private sealed class FakeRemapper : IChainedRegionRemapper
    {
        public ImmutableArray<CilExceptionRegion> Remapped { get; } = [Catch(0, 1, 1, 1)];

        public List<(ImmutableArray<CilExceptionRegion> Regions, ChainPlan Plan, LeavePlacement Placement)> Asked { get; } = [];

        public ImmutableArray<CilExceptionRegion> Remap(ImmutableArray<CilExceptionRegion> regions, ChainPlan plan, LeavePlacement placement)
        {
            Asked.Add((regions, plan, placement));
            return Remapped;
        }
    }
}
