// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class LoopReplacementBuilderTests
{
    private static readonly IdiomCall Call = new([Constant(1)], [Constant(10)], FillBranch);

    private static IReadOnlyList<LoopReplacement> Build(bool singleEntry, FakeSingleEntry? checker = null) =>
        new LoopReplacementBuilder(checker ?? new FakeSingleEntry(singleEntry)).Build(
            FillLoop(), new Dictionary<int, int>(), FillJump, FillCondition, Call);

    [Fact]
    public void PutsTheCallAheadOfTheEntryJumpWhereTheTestIsEnteredElsewhere()
    {
        var replacement = Assert.Single(Build(singleEntry: false));

        Assert.Equal(FillJump, replacement.Index);
        Assert.Equal([Shape(Constant(1)), Shape(FillLoop()[FillJump])], Shapes(replacement.Instructions));
    }

    [Fact]
    public void TurnsTheEntryJumpIntoALeaveAndRemovesTheTest()
    {
        var checker = new FakeSingleEntry(true);

        var replacements = Build(singleEntry: true, checker);

        Assert.Equal((FillCondition, FillBranch), Assert.Single(checker.Checked));
        Assert.Equal(
            [
                Shape(Constant(1)), Shape(FillLoop()[FillCondition]), Shape(Constant(10)),
                (CilOperation.BranchIfGreaterThanOrEqualSigned, new CilOperand.BranchTarget(FillLoop()[FillBranch].NextOffset)),
            ],
            Shapes(replacements[0].Instructions));
        Assert.Equal(FillJump, replacements[0].Index);
        Assert.Equal([FillCondition, FillCondition + 1, FillBranch], replacements.Skip(1).Select(entry => entry.Index));
        Assert.All(replacements.Skip(1), entry => Assert.Empty(entry.Instructions));
    }

    [Fact]
    public void RequiresItsCollaborators() =>
        Assert.Throws<ArgumentNullException>(() => new LoopReplacementBuilder(null!));

    private sealed class FakeSingleEntry(bool single) : ISingleEntryChecker
    {
        public List<(int Condition, int Branch)> Checked { get; } = [];

        public bool Check(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> entries, int condition, int branch)
        {
            Checked.Add((condition, branch));
            return single;
        }
    }
}
