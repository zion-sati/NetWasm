// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GuardedDivisors;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.GuardedDivisors.GuardedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GuardedDivisors;

using Code = (CilOperation Operation, CilOperand? Operand);
using Slot = (bool Argument, int Index);

// The checks, among those offered, whose divisor the instruction before them loads from a slot some test above them found
// non-zero.
public sealed class GuardedCheckFinderTests
{
    private readonly GuardedCheckFinder _finder = new(new SlotAccessReader());

    private static readonly Code[] Local1 =
    [
        Local(0), Branch(CilOperation.BranchIfFalse, 6), Constant(1), Local(0), I(CilOperation.Divide), I(CilOperation.Return),
        Constant(0), I(CilOperation.Return),
    ];

    // Blocks 1 (3 to 4) and 2 (5 to 7) both divide by argument 0.
    private static readonly Code[] Siblings =
    [
        Argument(0), Branch(CilOperation.BranchIfFalse, 5), Argument(0), I(CilOperation.Divide), I(CilOperation.Return),
        Argument(0), I(CilOperation.Divide), I(CilOperation.Return),
    ];

    [Fact]
    public void ADivisorLoadedJustBeforeTheCheckInATestedBlockIsProven() =>
        Assert.Equal([4], Find(Guarded, new() { [1] = (true, 0) }, [4]));

    [Fact]
    public void ALocalDivisorIsProvenLikeAnArgument() =>
        Assert.Equal([4], Find(Local1, new() { [1] = (false, 0) }, [4]));

    [Fact]
    public void AnotherSlotsTestProvesNothing() =>
        Assert.Empty(Find(Guarded, new() { [1] = (true, 1) }, [4]));

    [Fact]
    public void OnlyTheOffsetsOfferedAreChecked()
    {
        Assert.Empty(Find(Guarded, new() { [1] = (true, 0) }, []));
        Assert.Empty(Find(Guarded, new() { [1] = (true, 0) }, [5]));
    }

    [Fact]
    public void ABlocksFirstInstructionHasNoDivisorBeforeIt() =>
        Assert.Empty(Find(Guarded, new() { [1] = (true, 0) }, [2]));

    [Fact]
    public void ACheckOutsideTheTestedBlocksSubtreeIsNotProven()
    {
        // Block 2 is walked first and its test ends with it, so block 1's check, walked after, has none above it.
        Assert.Equal([6], Find(Siblings, new() { [2] = (true, 0) }, [3, 6]));
        Assert.Equal([3], Find(Siblings, new() { [1] = (true, 0) }, [3, 6]));
    }

    [Fact]
    public void NoTestsProveNothing() => Assert.Empty(Find(Guarded, [], [4]));

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var graph = Graph(Guarded);
        var numbering = Numbering(graph);
        var tests = new Dictionary<int, Slot>();
        var checks = new HashSet<int>();

        Assert.Throws<ArgumentNullException>(() => new GuardedCheckFinder(null!));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, numbering, tests, checks));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(graph, null!, tests, checks));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(graph, numbering, null!, checks));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(graph, numbering, tests, null!));
    }

    private int[] Find(Code[] code, Dictionary<int, Slot> tests, HashSet<int> checks)
    {
        var graph = Graph(code);
        return [.. _finder.Find(graph, Numbering(graph), tests, checks).Order()];
    }
}
