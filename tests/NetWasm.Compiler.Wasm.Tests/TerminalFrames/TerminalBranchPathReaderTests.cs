// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.TerminalFrames;

public sealed class TerminalBranchPathReaderTests
{
    // Each region's blocks are the code blocks it names; the arms leave as told.
    private sealed class Arms(bool firstLeaves, bool secondLeaves, bool straight = true)
        : IStructuredRegionBlockCollector, IRegionLeaveDecider, IStraightTailDecider
    {
        private int _asked;

        public int TailsAsked { get; private set; }

        public bool Collect(StructuredRegion region, HashSet<StructuredBlockId> blocks)
        {
            blocks.UnionWith(((StructuredSequence)region).Regions.Cast<StructuredCode>().Select(code => code.Occurrence.Block));
            return true;
        }

        public bool Decide(StructuredMethod method, StructuredRegion region) => _asked++ == 0 ? firstLeaves : secondLeaves;

        public bool Decide(StructuredMethod method, ImmutableArray<StructuredRegion> tail)
        {
            TailsAsked++;
            return straight;
        }
    }

    // Blocks 1 (before), 2 (the condition), 3 and 4 (the arms), 5 (after).
    private static readonly StructuredIf Branch = If(2, Sequence(Code(3)), Sequence(Code(4)));
    private static readonly StructuredMethod Run = Method(Sequence(Code(1), Branch, Code(5)), Block(1, Flow(2)));

    private static TerminalBranchPaths? Read(Arms arms, bool copyTails = true) =>
        new TerminalBranchPathReader(arms, arms, arms).Read(
            Facts(Run, [Set(1), Set(2, 3, 4), Set(5)], copyTails: copyTails), Branch, 1);

    private static string Show(TerminalBranchPaths paths) =>
        $"{TerminalFrameFixture.Show(paths.FirstArm)}|{TerminalFrameFixture.Show(paths.SecondArm)}|{TerminalFrameFixture.Show(paths.Common)}" +
        $"|{TerminalFrameFixture.Show(paths.Prefix.Length == 0 ? Sequence() : new(paths.Prefix))}|{TerminalFrameFixture.Show(new StructuredSequence(paths.Tail))}";

    [Theory]
    [InlineData(true, false, "3|4,5|1,2|1|5")]
    [InlineData(false, true, "3,5|4|1,2|1|5")]
    [InlineData(false, false, "3|4|1,2,5|1|5")]
    public void GivesTheTailToTheArmThatReachesIt(bool firstLeaves, bool secondLeaves, string expected)
    {
        var paths = Read(new(firstLeaves, secondLeaves))!;

        Assert.Equal(expected, Show(paths));
        Assert.Equal(firstLeaves != secondLeaves, paths.Early);
        Assert.Equal(firstLeaves, paths.FirstLeaves);
        Assert.Equal(secondLeaves, paths.SecondLeaves);
        Assert.False(paths.LeavesBeforeTail);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    public void TheFramedArmLeavesBeforeATailThatCannotBeCopied(bool copyTails, bool straight, bool leaves) =>
        Assert.Equal(leaves && !(copyTails && straight), Read(new(false, false, straight), copyTails)!.LeavesBeforeTail);

    [Fact]
    public void WithoutTailCopiesTheFramedArmLeavesAndTheTailIsNotExamined()
    {
        var arms = new Arms(false, false);

        Assert.True(Read(arms, copyTails: false)!.LeavesBeforeTail);
        Assert.Equal(0, arms.TailsAsked);
    }

    [Fact]
    public void ArmsThatBothLeaveHaveNoPlacement() => Assert.Null(Read(new(true, true)));

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var arms = new Arms(false, false);
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchPathReader(null!, arms, arms));
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchPathReader(arms, null!, arms));
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchPathReader(arms, arms, null!));
    }
}
