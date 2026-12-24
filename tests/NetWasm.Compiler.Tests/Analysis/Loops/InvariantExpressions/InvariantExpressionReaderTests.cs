// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions.ExpressionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions;

public sealed class InvariantExpressionReaderTests
{
    // Steps that push for "+", branch to the given instruction for ">n", jump there for "j n", pop for "-", write
    // local 0 for "w" and refuse "x".
    [Theory]
    [InlineData("+ >2 . .", 4, CliValueKind.I4, 1)]
    [InlineData("+ . . .", 0, CliValueKind.I4, 0)]
    [InlineData(">1 + x +", 2, CliValueKind.I4, 1)]
    [InlineData(">1 + + -", 4, CliValueKind.I4, 2)]
    [InlineData(">1 + + .", 2, CliValueKind.I4, 1)]
    public void TakesTheLongestRunThatLeavesOneScalarAfterABranch(string steps, int last, CliValueKind kind, int height)
    {
        var found = Read(steps);

        Assert.Equal(last == 0 ? null : new InvariantExpression(last, kind, height), found);
    }

    [Theory]
    [InlineData("landed on from outside")]
    [InlineData("a region's edge")]
    [InlineData("another stack arrives")]
    [InlineData("a temporary used later")]
    public void EndsTheRunWhereItCannotGoOn(string shape)
    {
        var found = shape switch
        {
            "landed on from outside" => Read(">1 + . . .", sources: new() { [2] = [5] }),
            "a region's edge" => Read(">1 + . . .", boundaries: [2]),
            // The branch at 0 carries an empty stack to 2, where one value is already pushed.
            "another stack arrives" => Read(">2 + . ."),
            _ => Read(">1 + w .", tail: I(CilOperation.LoadLocal, 0)),
        };

        Assert.Equal(shape == "another stack arrives" ? null : new InvariantExpression(2, CliValueKind.I4, 1), found);
    }

    // Past an unconditional jump only the jump's own state arrives at its target; where none does, the run ends.
    [Fact]
    public void GoesOnFromAJumpOnlyWhereItLands()
    {
        Assert.Equal(new InvariantExpression(3, CliValueKind.I4, 1), Read("+ j2 . .") is { } landed
            ? landed with { Last = 3 }
            : null);
        Assert.Null(Read("+ j3 . ."));
    }

    [Fact]
    public void LeavesAValueThatIsNoScalarAlone() => Assert.Null(Read("v >2 . ."));

    [Fact]
    public void RequiresItsSteps() => Assert.Throws<ArgumentNullException>(() => new InvariantExpressionReader(null!));

    private static InvariantExpression? Read(
        string steps, Dictionary<int, List<int>>? sources = null, int[]? boundaries = null, CilInstruction? tail = null)
    {
        var words = steps.Split(' ');
        var code = Numbered([
            .. words.Select(static word => word == "w" ? I(CilOperation.StoreLocal, 0) : I(CilOperation.Nop)),
            tail ?? I(CilOperation.Return)]);
        var scope = Scope(Body(code), sources: sources, boundaries: boundaries);
        return new InvariantExpressionReader(new Steps(words)).Read(scope, 0, words.Length);
    }

    private sealed class Steps(string[] words) : IExpressionStepper
    {
        public bool Apply(InvariantExpressionScope scope, int first, int index, ExpressionWalk walk)
        {
            var word = words[index];
            if (word == "x") return false;
            if (word == "-") walk.State.Stack.RemoveAt(walk.State.Stack.Count - 1);
            if (word is "+" or "v") walk.State.Stack.Add(word == "v" ? CliValueKind.V128 : CliValueKind.I4);
            if (word[0] is '>' or 'j')
            {
                walk.Pending[word[1] - '0'] = walk.State.Copy();
                walk.Branches++;
                walk.Reachable = word[0] == '>';
            }
            return true;
        }
    }
}
