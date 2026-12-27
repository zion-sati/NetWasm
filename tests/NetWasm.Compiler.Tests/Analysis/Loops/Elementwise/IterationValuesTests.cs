// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

// Whether a local passes on nothing but one iteration's value, over y = a[i] * 3 in local 2 of a loop with a sum in local 1.
public sealed class IterationValuesTests
{
    private static readonly CilInstruction[] Tripled = [.. Item(I4), Int(3), I(CilOperation.Multiply), Store(2)];
    private static readonly Element Value = new(Arg(0), 0, I4);

    [Theory]
    [InlineData("read by its iteration", true)]
    [InlineData("read by nothing", true)]
    [InlineData("written again before it is read behind the loop", true)]
    [InlineData("read behind the loop", false)]
    [InlineData("read by the next iteration", false)]
    [InlineData("read where its address is taken", false)]
    [InlineData("addressed before the loop writes it", false)]
    public void ALocalStandsForItsValueWhenNothingReadsItLater(string use, bool holds)
    {
        var sum = Folds(1, [Local(2)], CilOperation.Add);
        CilInstruction address = new(0, 0, CilOperation.LoadLocalAddress, new CilOperand.Index(2));
        var loop = use switch
        {
            "read by its iteration" => Loop([.. Tripled, .. sum], [Local(1)], I4, I4),
            "read by nothing" => Loop(Tripled, [Local(1)], I4, I4),
            "written again before it is read behind the loop" => Loop([.. Tripled, .. sum], [Int(5), Store(2), Local(2)], I4, I4),
            "read behind the loop" => Loop([.. Tripled, .. sum], [Local(2)], I4, I4),
            "read by the next iteration" => Loop([.. sum, .. Tripled], [Local(1)], I4, I4),
            "read where its address is taken" => Loop([.. Tripled, .. sum], [address], I4, I4),
            _ => Loop([.. Tripled, address, Store(3), .. sum], [Local(3)], I4, I4, CliTypeIdentity.ManagedByReference(I4)),
        };

        Assert.Equal(holds, Hold(loop, Value));
    }

    // Each place the method goes on at behind the vectors counts: at the loop's first instruction y is written first, and
    // behind the loop it is read.
    [Fact]
    public void EveryPlaceTheMethodGoesOnAtCounts()
    {
        var loop = Loop([.. Tripled, .. Folds(1, [Local(2)], CilOperation.Add)], [Local(2)], I4, I4);
        var values = Create(loop, new CilSlotLivenessAnalyzer(new SlotAccessReader()));
        var held = new Dictionary<int, ElementwiseNode> { [2] = Value };
        var behind = loop.Instructions.Length - 2;

        Assert.True(values.Hold(held, 3));
        Assert.False(values.Hold(held, behind));
        Assert.False(values.Hold(held, 3, behind));
    }

    // A narrower local, or one of another kind, changes the value it is given.
    [Theory]
    [InlineData("i4", CliValueKind.I4, true)]
    [InlineData("u4", CliValueKind.I4, true)]
    [InlineData("i4", CliValueKind.Unknown, true)]
    [InlineData("i2", CliValueKind.I4, false)]
    [InlineData("u1", CliValueKind.Unknown, false)]
    [InlineData("r4", CliValueKind.F8, false)]
    public void TheLocalHoldsTheWholeValue(string type, CliValueKind value, bool holds)
    {
        var local = type switch
        {
            "u4" => CliTypeIdentity.Primitive("u4", CliValueKind.I4),
            "i2" => CliTypeIdentity.Primitive("i2", CliValueKind.I4),
            "u1" => CliTypeIdentity.Primitive("u1", CliValueKind.I4),
            "r4" => F4,
            _ => I4,
        };

        Assert.Equal(holds, Hold(Loop(Tripled, [Local(1)], I4, local), new Invariant([], value)));
    }

    [Fact]
    public void AMethodWithAProtectedRegionHoldsNone()
    {
        var loop = Loop(Tripled, [Local(1)], I4, I4) with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] };

        Assert.False(Hold(loop, Value));
        // A loop that holds no value does not ask.
        Assert.True(Create(loop, new CilSlotLivenessAnalyzer(new SlotAccessReader())).Hold(new Dictionary<int, ElementwiseNode>(), 3));
    }

    // The loops of a method share its analysis, and one without held values makes none.
    [Fact]
    public void AMethodIsAnalyzedOnce()
    {
        var analyzer = new Counting();
        var loop = Loop(Tripled, [Local(1)], I4, I4);
        var values = Create(loop, analyzer);

        Assert.True(values.Hold(new Dictionary<int, ElementwiseNode>(), 3));
        Assert.Equal(0, analyzer.Analyses);
        Assert.True(values.Hold(new Dictionary<int, ElementwiseNode> { [2] = Value }, 3));
        Assert.True(values.Hold(new Dictionary<int, ElementwiseNode> { [2] = Value }, loop.Instructions.Length - 1));
        Assert.Equal(1, analyzer.Analyses);
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        var analyzer = new Counting();
        var loop = Loop(Tripled, [Local(1)], I4, I4);
        var indices = new Dictionary<int, int>();
        var values = Create(loop, analyzer);

        Assert.Equal("liveness", Assert.Throws<ArgumentNullException>(() => new IterationValuesFactory(null!)).ParamName);
        Assert.Equal("liveness", Assert.Throws<ArgumentNullException>(() => new IterationValues(null!, loop, indices)).ParamName);
        Assert.Equal("method", Assert.Throws<ArgumentNullException>(() => new IterationValues(analyzer, null!, indices)).ParamName);
        Assert.Equal("indices", Assert.Throws<ArgumentNullException>(() => new IterationValues(analyzer, loop, null!)).ParamName);
        Assert.Equal("values", Assert.Throws<ArgumentNullException>(() => values.Hold(null!)).ParamName);
        Assert.Equal("resumptions", Assert.Throws<ArgumentNullException>(() => values.Hold(new Dictionary<int, ElementwiseNode>(), null!)).ParamName);
    }

    private static bool Hold(CilMethodBody loop, ElementwiseNode value) => Create(loop, new CilSlotLivenessAnalyzer(new SlotAccessReader()))
        .Hold(new Dictionary<int, ElementwiseNode> { [2] = value }, ((CilOperand.BranchTarget)loop.Instructions[2].Operand).Offset);

    private static IIterationValues Create(CilMethodBody loop, ICilSlotLivenessAnalyzer analyzer) =>
        new IterationValuesFactory(analyzer).Create(loop, Enumerable.Range(0, loop.Instructions.Length).ToDictionary(static index => index));

    private sealed class Counting : ICilSlotLivenessAnalyzer
    {
        public int Analyses { get; private set; }

        public CilSlotLiveness Analyze(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, IEnumerable<(bool IsArgument, int Index)> slots)
        {
            Analyses++;
            return new CilSlotLivenessAnalyzer(new SlotAccessReader()).Analyze(instructions, indices, slots);
        }
    }
}
