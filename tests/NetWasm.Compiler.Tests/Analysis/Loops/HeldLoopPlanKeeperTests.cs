// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// Loops are written head-back with their plans: s<i> a slot tested (an argument), m<i> an access whose index is
// marked. An enclosing loop stays in the plan only where every loop it holds stays and its test covers that one's
// slots; a held loop's marks alone never take it out.
public sealed class HeldLoopPlanKeeperTests
{
    [Theory]
    // One loop, or loops apart, stay.
    [InlineData("10-20:s1", "10-20")]
    [InlineData("10-20:s1 30-40:s2", "10-20 30-40")]
    // A held loop whose slots the enclosing loop's test covers stays held in it, whatever its marks.
    [InlineData("10-50:s1,s2 20-30:s1", "10-50 20-30")]
    [InlineData("10-50:s1,m21,m22 20-30:m21", "10-50 20-30")]
    [InlineData("10-50:s1 20-30:", "10-50 20-30")]
    [InlineData("10-50:s1 20-30:m21", "10-50 20-30")]
    [InlineData("10-50:m22 20-30:m21", "10-50 20-30")]
    [InlineData("10-50:s1,m21 20-30:s1,m21,m23", "10-50 20-30")]
    // A slot the enclosing loop does not test takes it out, marks or none.
    [InlineData("10-50:s1 20-30:s2", "20-30")]
    [InlineData("10-50:s1,m21 20-30:s2,m21", "20-30")]
    [InlineData("10-50:m21 20-30:s1", "20-30")]
    // A loop whose held loop is out is out in turn; loops apart from it stay.
    [InlineData("10-90:s1,s2 20-50:s1 30-40:s2", "30-40")]
    [InlineData("10-90:s1 20-40:s1 50-80:s2 60-70:s3", "20-40 60-70")]
    [InlineData("10-50:s1 20-30:s2 60-70:s1", "20-30 60-70")]
    public void KeepsAnEnclosingLoopOnlyWhereItCoversTheLoopsItHolds(string plan, string kept)
    {
        var loops = plan.Split(' ').Select(Loop).ToImmutableArray();

        var result = new HeldLoopPlanKeeper(new Planner(loops)).Plan(null!);

        Assert.Equal(kept, string.Join(" ", result.OrderBy(static loop => loop.Head).Select(static loop => $"{loop.Head}-{loop.Back}")));
        if (kept.Split(' ').Length == loops.Length) Assert.Equal(loops, result);
    }

    [Fact]
    public void RejectsAMissingPlanner() =>
        Assert.Throws<ArgumentNullException>(() => new HeldLoopPlanKeeper(null!));

    private static InvariantSlotLoop Loop(string text)
    {
        var (span, items) = (text.Split(':')[0].Split('-'), text.Split(':')[1].Split(',', StringSplitOptions.RemoveEmptyEntries));
        var slots = items.Where(static item => item[0] == 's')
            .Select(static item => new InvariantSlot(true, int.Parse(item[1..], CultureInfo.InvariantCulture), null, false)).ToImmutableArray();
        var marks = items.Where(static item => item[0] == 'm').Select(static item => int.Parse(item[1..], CultureInfo.InvariantCulture)).ToArray();
        var head = int.Parse(span[0], CultureInfo.InvariantCulture);
        return new InvariantSlotLoop(head, head + 1, int.Parse(span[1], CultureInfo.InvariantCulture), [], slots, false)
        {
            Ranges = marks.Length == 0
                ? null
                : new LoopElementRanges([], 0, [], marks.ToImmutableDictionary(static mark => mark, static _ => ImmutableArray<CilInstruction>.Empty)),
        };
    }

    private sealed class Planner(ImmutableArray<InvariantSlotLoop> loops) : ILoopInvariantSlotPlanner
    {
        public ImmutableArray<InvariantSlotLoop> Plan(ValidatedControlFlowGraph controlFlow) => loops;
    }
}
