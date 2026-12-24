// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.SlotSharingFixtures;

namespace NetWasm.Compiler.Tests;

// Candidates of one type that never appear in one block share a slot; every other local keeps a slot of its own.
public sealed class BlockLocalSlotAssignerTests
{
    [Fact]
    public void CandidatesInDifferentBlocksShareTheFirstSlotOfTheirType()
    {
        var slots = Assigner().Assign(Locals(IntType, IntType, IntType), Appearances([true, true, true], [0], [1], [2]));

        Assert.Equal([0, 0, 0], slots.Index);
        Assert.Equal([0], slots.First);
        Assert.Equal(1, slots.Count);
    }

    [Fact]
    public void CandidatesInOneBlockTakeSlotsOfTheirOwn()
    {
        var slots = Assigner().Assign(Locals(IntType, IntType, IntType), Appearances([true, true, true], [0, 1], [1], [2]));

        Assert.Equal([0, 1, 0], slots.Index);
        Assert.Equal([0, 1], slots.First);
    }

    [Fact]
    public void LocalsOfDifferentTypesDoNotShare()
    {
        var slots = Assigner().Assign(Locals(IntType, BoolType, IntType), Appearances([true, true, true], [0], [1], [2]));

        Assert.Equal([0, 1, 0], slots.Index);
        Assert.Equal([0, 1], slots.First);
    }

    [Fact]
    public void ALocalThatIsNoCandidateKeepsASlotOfItsOwn()
    {
        var slots = Assigner().Assign(Locals(IntType, IntType, IntType), Appearances([true, false, true], [0], null, [1]));

        Assert.Equal([0, 1, 0], slots.Index);
        Assert.Equal([0, 1], slots.First);
    }

    [Fact]
    public void ACandidateNoBlockNamesTakesTheFirstSlotOfItsType()
    {
        var slots = Assigner().Assign(Locals(IntType, IntType), Appearances([true, true], [0], null));

        Assert.Equal([0, 0], slots.Index);
    }

    [Fact]
    public void ATypeWithNoSlotYetGetsItsOwnList()
    {
        var slots = Assigner().Assign(Locals(ObjectType, IntType, ObjectType), Appearances([true, true, true], [0], [0], [1]));

        Assert.Equal([0, 1, 0], slots.Index);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => Assigner().Assign(null!, Appearances([true], [0])));
        Assert.Throws<ArgumentNullException>(() => Assigner().Assign(Locals(IntType), null!));
    }

    private static BlockLocalSlotAssigner Assigner() => new();

    private static ShareableLocals Locals(params CliTypeIdentity[] types) =>
        new([.. types.Select(_ => true)], [.. types.Select(type => (type.StackKind, type))]);

    private static BlockLocalAppearances Appearances(bool[] candidates, params int[]?[] blocks) =>
        new(candidates, [.. blocks.Select(local => local is null ? null : local.ToList())]);
}
