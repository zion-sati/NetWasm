// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class SelfContainedWayFinderTests
{
    private readonly SelfContainedWayFinder _finder = new();

    [Fact]
    public void EveryInputIsNeeded()
    {
        var graph = State().Graph;
        Assert.Throws<ArgumentNullException>("graph", () => { _finder.Find(null!, [], static _ => true); });
        Assert.Throws<ArgumentNullException>("entries", () => { _finder.Find(graph, null!, static _ => true); });
        Assert.Throws<ArgumentNullException>("isCode", () => { _finder.Find(graph, [], null!); });
    }

    // 1 goes to 3, which ends. 2 goes by 4 and 5 to 6, where 7 goes too, and that ends at 8.
    [Theory]
    [InlineData("1,2", null, "1")]
    [InlineData("1,2,7", null, "1")]
    [InlineData("2,7", null, "")]
    [InlineData("1,3", null, "")]
    [InlineData("1,1,2", null, "1")]
    [InlineData("1,2", 3, "")]
    [InlineData("1,2", 1, "")]
    [InlineData("", null, "")]
    public void CodeThatEndsBeforeItMeetsAnotherIsContained(string entries, int? other, string contained) =>
        Assert.Equal(contained, string.Join(",", _finder.Find(
            State([(1, 3), (2, 4), (4, 5), (5, 6), (7, 6), (6, 8)]).Graph,
            [.. entries.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(static entry => entry[0] - '0')],
            block => block != other).Order()));

    // 1 and 2 have met at 4 before 3, by 5 and 6, ends: only that keeps all three from meeting.
    [Fact]
    public void TheCodeIsReadUntilTheOthersHaveMet() =>
        Assert.Equal([3], _finder.Find(State([(1, 4), (2, 4), (3, 5), (5, 6), (4, 7), (7, 8), (8, 9)]).Graph, [1, 2, 3], static _ => true));

    // 1 alone runs on once 2 has ended, by 4 and 5 to 6. No block it goes on to is read.
    [Fact]
    public void AWayThatRunsOnAloneIsReadNoFurther()
    {
        var read = new HashSet<int>();

        _finder.Find(State([(2, 3), (1, 4), (4, 5), (5, 6), (6, 7), (7, 8)]).Graph, [1, 2], block => { read.Add(block); return true; });

        Assert.DoesNotContain(7, read);
    }

    // 1 leaves for the block at 5 and 2 branches there. For code that ends before that block, the leave is an end.
    [Fact]
    public void ALeaveOutOfTheCodeEndsIt()
    {
        var graph = ControlFlowGraphBuilder.Build(Body(CliValueKind.Void, 1, [CliValueKind.I4],
            I(0, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            I(3, CilOperation.Nop),
            I(4, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            I(5, CilOperation.Return)));

        Assert.Equal([1], _finder.Find(graph, [1, 2], static block => block is 1 or 2));
        Assert.Empty(_finder.Find(graph, [1, 2], static _ => true));
    }
}
