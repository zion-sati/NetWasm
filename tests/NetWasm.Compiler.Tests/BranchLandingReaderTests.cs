// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using static SwitchDecidedBodies;

// The branches that land on each instruction of a body, by the index of the branch.
public sealed class BranchLandingReaderTests
{
    private readonly BranchLandingReader _reader = new();

    // The branch at 1 lands at 4; the branch at 3 lands at 4 too; the branch at 5 lands at 0.
    [Fact]
    public void ReadsTheBranchesThatLandOnEachInstruction()
    {
        var body = Body(Load(0), Branch(CilOperation.Branch, 4), Load(1), Branch(CilOperation.BranchIfTrue, 4), Load(2),
            Branch(CilOperation.Branch, 0), Return());

        var landings = _reader.Read(body.Instructions, Indices(body));

        Assert.Equal(2, landings.ByLanding.Count);
        Assert.Equal([1, 3], landings.ByLanding[4]);
        Assert.Equal([5], landings.ByLanding[0]);
    }

    [Fact]
    public void ABranchToAnOffsetThatIsNoInstructionLandsNowhere()
    {
        var body = Body(Load(0), Branch(CilOperation.Branch, 99), Return());

        Assert.Empty(_reader.Read(body.Instructions, Indices(body)).ByLanding);
    }

    [Fact]
    public void ABodyWithNoBranchesIsLandedInNowhere()
    {
        var body = Body(Load(0), Return());

        Assert.Empty(_reader.Read(body.Instructions, Indices(body)).ByLanding);
    }

    // The instructions are indexed by their offsets, which need not be their positions.
    [Fact]
    public void TheLandingIsTheIndexOfTheInstructionAtTheTargetOffset()
    {
        var body = Body(Load(0), Branch(CilOperation.Branch, 20), Load(1), Return());
        var instructions = body.Instructions.Select(static (instruction, index) => instruction with { Offset = index * 10 }).ToImmutableArray();
        var indices = new Dictionary<int, int> { [0] = 0, [10] = 1, [20] = 2, [30] = 3 };

        var landings = _reader.Read(instructions, indices);

        Assert.Equal([1], landings.ByLanding[2]);
    }
}
