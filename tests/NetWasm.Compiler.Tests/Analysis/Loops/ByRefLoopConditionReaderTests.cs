// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// The loop condition readers over in-memory loops, each a nop at its head (0) followed by its body, then its condition,
// whose last instruction is the back edge: `i < bound`, `i <= bound` and `bound - i >= minimum` with the counter rising before the
// condition, `i >= bound` with it falling before the condition, `i >= minimum` with it falling first, and the first reader that
// recognizes a loop.
public sealed class ByRefLoopConditionReaderTests
{
    private const CliValueKind Integer = CliValueKind.I4;
    private const CliValueKind Native = CliValueKind.NativeInt;

    private static readonly AssemblyIdentity Assembly = new("ByRefLoopConditionUnitTests");
    private static readonly MethodDefinitionModel Owner =
        new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 0);

    [Fact]
    public void ACounterBelowABoundReadsFromTheHeadToItsUpdate()
    {
        var loop = Loop([Integer], [.. Rising(4)], [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()).Read(loop));

        Assert.Equal((0, 1, 4, 0, 1), (read.Counter, read.UpdateFrom, read.UpdateTo, read.ReadsFrom, read.ReadsTo));
        Assert.Equal(["LoadArgument 1"], Text(read.Bound));
        Assert.Equal(["LoadLocal 0"], Text(read.LowestBase));
        Assert.Equal(["LoadArgument 1"], Text(read.HighestBase));
        Assert.Equal((0, -1), (read.LowestOffset, read.HighestOffset));
        // A step of 4 must not carry the counter past int.MaxValue on its way out.
        Assert.Equal(["LoadArgument 1", $"LoadInt32 {int.MaxValue - 3}", "CompareGreaterThanSigned"], Text(read.Failure));
    }

    [Fact]
    public void ANativeCounterSteppingByOneNeedsNoTestOfItsOwn()
    {
        var loop = Loop([Native], [.. Rising(1, native: true)], [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()).Read(loop));

        Assert.Empty(read.Failure);
        Assert.Equal(5, read.UpdateTo);
    }

    [Fact]
    public void ANativeCounterSteppingByMoreComparesWithAWidenedLimit()
    {
        var loop = Loop([Native], [.. Rising(2, native: true)], [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()).Read(loop));

        Assert.Equal(["LoadArgument 1", $"LoadInt32 {int.MaxValue - 1}", "ConvertNativeInt", "CompareGreaterThanSigned"],
            Text(read.Failure));
    }

    public static TheoryData<string, (CilOperation, CilOperand)[]> OtherBoundedLoops() => new()
    {
        { "another back edge", [.. Rising(1), Load(0), Argument(1), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "an argument before the bound", [.. Rising(1), Argument(1), Load(0), Back(CilOperation.BranchIfLessThanSigned)] },
        { "no update", [Simple(CilOperation.Nop), Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)] },
        { "a falling update", [.. Falling(1), Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)] },
        { "an update of another local", [Load(1), Constant(1), Simple(CilOperation.Add), Store(1), Load(0), Argument(1),
            Back(CilOperation.BranchIfLessThanSigned)] },
        { "an update storing another local", [Load(0), Constant(1), Simple(CilOperation.Add), Store(1), Load(0), Argument(1),
            Back(CilOperation.BranchIfLessThanSigned)] },
        { "an update by a variable", [Load(0), Argument(2), Simple(CilOperation.Add), Store(0), Load(0), Argument(1),
            Back(CilOperation.BranchIfLessThanSigned)] },
        { "an update by 0", [Load(0), Constant(0), Simple(CilOperation.Add), Store(0), Load(0), Argument(1),
            Back(CilOperation.BranchIfLessThanSigned)] },
        { "an update from another local", [Load(1), Constant(1), Simple(CilOperation.Add), Store(0), Load(0), Argument(1),
            Back(CilOperation.BranchIfLessThanSigned)] },
        { "an update cut short by the head", [Constant(1), Simple(CilOperation.Add), Store(0), Load(0), Argument(1),
            Back(CilOperation.BranchIfLessThanSigned)] },
    };

    [Theory]
    [MemberData(nameof(OtherBoundedLoops))]
    public void ABoundedCounterReaderLeavesOtherLoopsAlone(string shape, (CilOperation, CilOperand)[] code)
    {
        var condition = code.Length - 2;
        var loop = Loop([Integer, Integer], [.. code[..(condition - 1)]], [.. code[(condition - 1)..]]);

        Assert.True(new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()).Read(loop) is null, shape);
    }

    [Fact]
    public void ABranchIntoTheUpdateLeavesTheLoopAlone()
    {
        // A branch reaches the update's add, so a path could skip its load.
        var loop = Loop([Integer], [.. Rising(1)], [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)]) with
        {
            Targets = new HashSet<int> { 0, 3 },
        };

        Assert.Null(new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()).Read(loop));
    }

    [Theory]
    [InlineData(true, 8)]
    [InlineData(false, 7)]
    public void WhatIsLeftBoundsTheCounterToBoundLessTheMinimum(bool inclusive, int constant)
    {
        var loop = Loop([Integer], [.. Rising(8)], [Argument(1), Load(0), Simple(CilOperation.Subtract), Constant(constant),
            Back(inclusive ? CilOperation.BranchIfGreaterThanOrEqualSigned : CilOperation.BranchIfGreaterThanSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()).Read(loop));

        Assert.Equal((0, 0, 1), (read.Counter, read.ReadsFrom, read.ReadsTo));
        Assert.Equal(["LoadArgument 1"], Text(read.Bound));
        Assert.Equal(["LoadLocal 0"], Text(read.LowestBase));
        Assert.Equal(["LoadArgument 1"], Text(read.HighestBase));
        Assert.Equal((0, -8), (read.LowestOffset, read.HighestOffset));
        Assert.Equal(["LoadArgument 1", "LoadLocal 0", "BitwiseOr", "LoadInt32 0", "CompareLessThanSigned"], Text(read.Failure));
    }

    [Fact]
    public void ANativeCounterCountsWhatIsLeftWithTheConstantWidened()
    {
        var loop = Loop([Native], [.. Rising(4, native: true)], [Argument(1), Load(0), Simple(CilOperation.Subtract), Constant(4),
            Simple(CilOperation.ConvertNativeInt), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()).Read(loop));

        Assert.Equal(["LoadArgument 1", "LoadLocal 0", "BitwiseOr", "LoadInt32 0", "ConvertNativeInt", "CompareLessThanSigned"],
            Text(read.Failure));
    }

    [Fact]
    public void NopsBetweenTheConditionsInstructionsAreSkipped()
    {
        var loop = Loop([Integer], [.. Rising(8)], [Argument(1), Simple(CilOperation.Nop), Load(0), Simple(CilOperation.Nop),
            Simple(CilOperation.Subtract), Simple(CilOperation.Nop), Constant(8), Simple(CilOperation.Nop),
            Back(CilOperation.BranchIfGreaterThanOrEqualSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()).Read(loop));

        Assert.Equal(["LoadArgument 1", "Nop"], Text(read.Bound));
    }

    public static TheoryData<string, CliValueKind, (CilOperation, CilOperand)[]> OtherRemainingConditions() => new()
    {
        { "a counter below a bound", Integer, [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)] },
        { "at least nothing left", Integer,
            [Argument(1), Load(0), Simple(CilOperation.Subtract), Constant(0), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "more than int.MaxValue left", Integer,
            [Argument(1), Load(0), Simple(CilOperation.Subtract), Constant(int.MaxValue), Back(CilOperation.BranchIfGreaterThanSigned)] },
        { "an int counter against a widened constant", Integer,
            [Argument(1), Load(0), Simple(CilOperation.Subtract), Constant(8), Simple(CilOperation.ConvertNativeInt),
                Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "a native counter against an int constant", Native,
            [Argument(1), Load(0), Simple(CilOperation.Subtract), Constant(8), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "a variable minimum", Integer,
            [Argument(1), Load(0), Simple(CilOperation.Subtract), Argument(2), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "a sum", Integer,
            [Argument(1), Load(0), Simple(CilOperation.Add), Constant(8), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "an argument counter", Integer,
            [Argument(1), Argument(0), Simple(CilOperation.Subtract), Constant(8), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "a counter above a constant", Integer, [Load(0), Constant(8), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "no bound before the counter", Integer,
            [Simple(CilOperation.Nop), Simple(CilOperation.Nop), Simple(CilOperation.Subtract), Constant(8),
                Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "only a constant", Integer, [Constant(8), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
    };

    [Theory]
    [MemberData(nameof(OtherRemainingConditions))]
    public void ARemainingCountReaderLeavesOtherConditionsAlone(string shape, CliValueKind counter, (CilOperation, CilOperand)[] condition)
    {
        var loop = Loop([counter], [.. Rising(8, native: counter == Native)], condition);

        Assert.True(new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()).Read(loop) is null, shape);
    }

    [Fact]
    public void WhatIsLeftWithoutARisingUpdateIsLeftAlone()
    {
        var loop = Loop([Integer], [.. Falling(8)], [Argument(1), Load(0), Simple(CilOperation.Subtract), Constant(8),
            Back(CilOperation.BranchIfGreaterThanOrEqualSigned)]);

        Assert.Null(new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()).Read(loop));
    }

    [Theory]
    [InlineData(true, 8)]
    [InlineData(false, 7)]
    public void AFallingCounterReadsAfterItsUpdateFromTheMinimumLessTheStep(bool inclusive, int constant)
    {
        // length -= 8; ...; while (length >= 8)
        var loop = Loop([Integer], [.. Falling(8), Simple(CilOperation.Nop)], [Load(0), Constant(constant),
            Back(inclusive ? CilOperation.BranchIfGreaterThanOrEqualSigned : CilOperation.BranchIfGreaterThanSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new FallingCounterConditionReader(CounterUpdateReaderFactory.FallingFirst()).Read(loop));

        Assert.Equal((0, 1, 4, 5, 6), (read.Counter, read.UpdateFrom, read.UpdateTo, read.ReadsFrom, read.ReadsTo));
        Assert.Equal([$"LoadInt32 {constant}"], Text(read.Bound));
        Assert.Equal(["LoadInt32 0"], Text(read.LowestBase));
        Assert.Equal(["LoadLocal 0"], Text(read.HighestBase));
        Assert.Equal((0, -8), (read.LowestOffset, read.HighestOffset));
        Assert.Empty(read.Failure);
    }

    [Fact]
    public void AFallingNativeCounterWidensItsConstants()
    {
        // The tail: while (length > 0) { length--; ... }, with nops before the update.
        var loop = Loop([Native], [Simple(CilOperation.Nop), .. Falling(1, native: true)], [Load(0), Constant(0),
            Simple(CilOperation.ConvertNativeInt), Back(CilOperation.BranchIfGreaterThanSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new FallingCounterConditionReader(CounterUpdateReaderFactory.FallingFirst()).Read(loop));

        Assert.Equal(["LoadInt32 0", "ConvertNativeInt"], Text(read.Bound));
        Assert.Equal(["LoadInt32 0", "ConvertNativeInt"], Text(read.LowestBase));
        Assert.Equal(-1, read.HighestOffset);
        Assert.Equal(2, read.UpdateFrom);
    }

    public static TheoryData<string, CliValueKind, (CilOperation, CilOperand)[], (CilOperation, CilOperand)[]> OtherFallingLoops() => new()
    {
        { "a counter below a bound", Integer, Falling(1), [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)] },
        { "an argument compared", Integer, Falling(1), [Argument(0), Constant(0), Back(CilOperation.BranchIfGreaterThanSigned)] },
        { "a variable minimum", Integer, Falling(1), [Load(0), Argument(1), Back(CilOperation.BranchIfGreaterThanSigned)] },
        { "an expression compared", Integer, Falling(1),
            [Load(0), Constant(1), Simple(CilOperation.Add), Back(CilOperation.BranchIfGreaterThanSigned)] },
        { "an unwidened native constant", Native, Falling(1, native: true),
            [Load(0), Constant(0), Simple(CilOperation.Nop), Back(CilOperation.BranchIfGreaterThanSigned)] },
        { "a minimum of 0", Integer, Falling(1), [Load(0), Constant(0), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "a minimum past int.MaxValue", Integer, Falling(1),
            [Load(0), Constant(int.MaxValue), Back(CilOperation.BranchIfGreaterThanSigned)] },
        { "a rising update", Integer, Rising(1), [Load(0), Constant(1), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "an update by 0", Integer, [Load(0), Constant(0), Simple(CilOperation.Subtract), Store(0)],
            [Load(0), Constant(1), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "something before the update", Integer, [Argument(1), Simple(CilOperation.Pop), .. Falling(1)],
            [Load(0), Constant(1), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "an update that does not store", Integer, [Load(0), Constant(1), Simple(CilOperation.Subtract), Simple(CilOperation.Pop)],
            [Load(0), Constant(1), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "an update the condition cuts short", Integer, [Load(0), Constant(1)],
            [Load(0), Constant(1), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
    };

    [Theory]
    [MemberData(nameof(OtherFallingLoops))]
    public void AFallingCounterReaderLeavesOtherLoopsAlone(
        string shape, CliValueKind counter, (CilOperation, CilOperand)[] body, (CilOperation, CilOperand)[] condition)
    {
        var loop = Loop([counter], body, condition);

        Assert.True(new FallingCounterConditionReader(CounterUpdateReaderFactory.FallingFirst()).Read(loop) is null, shape);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void AnInclusiveBoundReadsTheCounterUpToTheBound(int step)
    {
        var loop = Loop([Integer], [.. Rising(step)], [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanOrEqualSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new InclusiveCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()).Read(loop));

        Assert.Equal((0, 1, 4, 0, 1), (read.Counter, read.UpdateFrom, read.UpdateTo, read.ReadsFrom, read.ReadsTo));
        Assert.Equal(["LoadArgument 1"], Text(read.Bound));
        Assert.Equal(["LoadLocal 0"], Text(read.LowestBase));
        Assert.Equal(["LoadArgument 1"], Text(read.HighestBase));
        Assert.Equal((0, 0), (read.LowestOffset, read.HighestOffset));
        // The counter passes the bound by its step, which must not carry it past int.MaxValue: a bound of int.MaxValue
        // fails even for a step of 1.
        Assert.Equal(["LoadArgument 1", $"LoadInt32 {int.MaxValue - step}", "CompareGreaterThanSigned"], Text(read.Failure));
    }

    [Fact]
    public void AnInclusiveNativeCounterComparesWithAWidenedLimit()
    {
        var loop = Loop([Native], [.. Rising(1, native: true)], [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanOrEqualSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new InclusiveCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()).Read(loop));

        Assert.Equal(["LoadArgument 1", $"LoadInt32 {int.MaxValue - 1}", "ConvertNativeInt", "CompareGreaterThanSigned"],
            Text(read.Failure));
    }

    public static TheoryData<string, (CilOperation, CilOperand)[]> OtherInclusiveLoops() => new()
    {
        { "an exclusive back edge", [.. Rising(1), Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)] },
        { "an argument before the bound", [.. Rising(1), Argument(1), Load(0), Back(CilOperation.BranchIfLessThanOrEqualSigned)] },
        { "no update", [Simple(CilOperation.Nop), Load(0), Argument(1), Back(CilOperation.BranchIfLessThanOrEqualSigned)] },
        { "a falling update", [.. Falling(1), Load(0), Argument(1), Back(CilOperation.BranchIfLessThanOrEqualSigned)] },
    };

    [Theory]
    [MemberData(nameof(OtherInclusiveLoops))]
    public void AnInclusiveCounterReaderLeavesOtherLoopsAlone(string shape, (CilOperation, CilOperand)[] code)
    {
        var condition = code.Length - 2;
        var loop = Loop([Integer, Integer], [.. code[..(condition - 1)]], [.. code[(condition - 1)..]]);

        Assert.True(new InclusiveCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()).Read(loop) is null, shape);
    }

    [Theory]
    [InlineData(true, 1, 0, int.MinValue + 1)]
    [InlineData(false, 1, 1, int.MinValue)]
    [InlineData(true, 2, 0, int.MinValue + 2)]
    public void ADescendingCounterReadsFromTheBoundUpToItsValueOnEntry(bool inclusive, int step, int lowest, int limit)
    {
        var loop = Loop([Integer], [.. Falling(step)], [Load(0), Argument(1),
            Back(inclusive ? CilOperation.BranchIfGreaterThanOrEqualSigned : CilOperation.BranchIfGreaterThanSigned)]);

        var read = Assert.IsType<ByRefLoopCondition>(new DescendingCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.FallingBeforeCondition()).Read(loop));

        Assert.Equal((0, 1, 4, 0, 1), (read.Counter, read.UpdateFrom, read.UpdateTo, read.ReadsFrom, read.ReadsTo));
        Assert.Equal(["LoadArgument 1"], Text(read.Bound));
        // `i > bound` reads bound + 1 at least.
        Assert.Equal(["LoadArgument 1"], Text(read.LowestBase));
        Assert.Equal(["LoadLocal 0"], Text(read.HighestBase));
        Assert.Equal((lowest, 0), (read.LowestOffset, read.HighestOffset));
        // The counter falls below its least value by its step, which must not carry it past int.MinValue.
        Assert.Equal(["LoadArgument 1", $"LoadInt32 {limit}", "CompareLessThanSigned"], Text(read.Failure));
    }

    public static TheoryData<string, CliValueKind, (CilOperation, CilOperand)[]> OtherDescendingLoops() => new()
    {
        { "a rising counter's back edge", Integer, [.. Falling(1), Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)] },
        { "an argument before the bound", Integer, [.. Falling(1), Argument(1), Load(0), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "a rising update", Integer, [.. Rising(1), Load(0), Argument(1), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "an update before the body", Integer, [.. Falling(1), Simple(CilOperation.Nop), Simple(CilOperation.Pop), Load(0), Argument(1),
            Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
        { "a native counter", Native, [.. Falling(1, native: true), Load(0), Argument(1),
            Back(CilOperation.BranchIfGreaterThanOrEqualSigned)] },
    };

    [Theory]
    [MemberData(nameof(OtherDescendingLoops))]
    public void ADescendingCounterReaderLeavesOtherLoopsAlone(string shape, CliValueKind counter, (CilOperation, CilOperand)[] code)
    {
        var condition = code.Length - 2;
        var loop = Loop([counter, Integer], [.. code[..(condition - 1)]], [.. code[(condition - 1)..]]);

        Assert.True(new DescendingCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.FallingBeforeCondition()).Read(loop) is null, shape);
    }

    // `i + 3 < bound`, `i - 1 < bound`, `i + 3 <= bound` and `i - 1 >= bound`: what follows the counter's load changes it
    // before the bound is loaded, so the bound does not stand alone and the reader leaves the loop alone.
    public static TheoryData<string> CountersWithAnOffset() =>
        ["i + 3 < bound", "i - 1 < bound", "i + 3 <= bound", "i - 1 >= bound"];

    [Theory]
    [MemberData(nameof(CountersWithAnOffset))]
    public void AReaderLeavesACounterWithAnOffsetAlone(string shape)
    {
        var expressions = new StandaloneExpressionClassifier();
        (IByRefLoopConditionReader reader, (CilOperation, CilOperand)[] update, CilOperation offset, CilOperation back) = shape switch
        {
            "i + 3 < bound" => (new BoundedCounterConditionReader(expressions, CounterUpdateReaderFactory.Rising()), Rising(1), CilOperation.Add,
                CilOperation.BranchIfLessThanSigned),
            "i - 1 < bound" => (new BoundedCounterConditionReader(expressions, CounterUpdateReaderFactory.Rising()), Rising(1), CilOperation.Subtract,
                CilOperation.BranchIfLessThanSigned),
            "i + 3 <= bound" => (new InclusiveCounterConditionReader(expressions, CounterUpdateReaderFactory.Rising()), Rising(1), CilOperation.Add,
                CilOperation.BranchIfLessThanOrEqualSigned),
            _ => ((IByRefLoopConditionReader)new DescendingCounterConditionReader(expressions, CounterUpdateReaderFactory.FallingBeforeCondition()), Falling(1), CilOperation.Subtract,
                CilOperation.BranchIfGreaterThanOrEqualSigned),
        };
        var loop = Loop([Integer], [.. update],
            [Load(0), Constant(offset == CilOperation.Add ? 3 : 1), Simple(offset), Argument(1), Back(back)]);

        Assert.Null(reader.Read(loop));
    }

    // Each of the three asks about the bound it found, and reads no loop whose bound the classifier says does not stand
    // alone.
    [Fact]
    public void EachReaderAsksWhetherItsBoundStandsAlone()
    {
        var expressions = new RefusingExpressions();
        (IByRefLoopConditionReader Reader, ByRefLoop Loop)[] readers =
        [
            (new BoundedCounterConditionReader(expressions, CounterUpdateReaderFactory.Rising()),
                Loop([Integer], [.. Rising(1)], [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)])),
            (new InclusiveCounterConditionReader(expressions, CounterUpdateReaderFactory.Rising()),
                Loop([Integer], [.. Rising(1)], [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanOrEqualSigned)])),
            (new DescendingCounterConditionReader(expressions, CounterUpdateReaderFactory.FallingBeforeCondition()),
                Loop([Integer], [.. Falling(1)], [Load(0), Argument(1), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)])),
        ];

        Assert.All(readers, pair => Assert.Null(pair.Reader.Read(pair.Loop)));
        Assert.Equal(3, expressions.Asked.Count);
        Assert.All(expressions.Asked, bound => Assert.Equal(["LoadArgument 1"], Text(bound)));
        Assert.Throws<ArgumentNullException>(() => new BoundedCounterConditionReader(null!, CounterUpdateReaderFactory.Rising()));
        Assert.Throws<ArgumentNullException>(() => new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), null!));
        Assert.Throws<ArgumentNullException>(() => new InclusiveCounterConditionReader(null!, CounterUpdateReaderFactory.Rising()));
        Assert.Throws<ArgumentNullException>(() => new InclusiveCounterConditionReader(new StandaloneExpressionClassifier(), null!));
        Assert.Throws<ArgumentNullException>(() => new DescendingCounterConditionReader(null!, CounterUpdateReaderFactory.FallingBeforeCondition()));
        Assert.Throws<ArgumentNullException>(() => new DescendingCounterConditionReader(new StandaloneExpressionClassifier(), null!));
    }

    [Fact]
    public void EveryReaderRejectsAMissingLoop()
    {
        Assert.Throws<ArgumentNullException>(() => new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()).Read(null!));
        Assert.Throws<ArgumentNullException>(() => new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()).Read(null!));
        Assert.Throws<ArgumentNullException>(() => new FallingCounterConditionReader(CounterUpdateReaderFactory.FallingFirst()).Read(null!));
        Assert.Throws<ArgumentNullException>(() => new InclusiveCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()).Read(null!));
        Assert.Throws<ArgumentNullException>(() => new DescendingCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.FallingBeforeCondition()).Read(null!));
    }

    [Fact]
    public void TheFirstReaderThatRecognizesTheLoopReadsIt()
    {
        var readers = new ByRefLoopConditionReaders(new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()), new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()));
        var below = Loop([Integer], [.. Rising(1)], [Load(0), Argument(1), Back(CilOperation.BranchIfLessThanSigned)]);
        var neither = Loop([Integer], [.. Rising(1)], [Load(0), Argument(1), Back(CilOperation.BranchIfEqual)]);

        Assert.Equal(["LoadArgument 1"], Text(Assert.IsType<ByRefLoopCondition>(readers.Read(below)).HighestBase));
        Assert.Null(readers.Read(neither));
        Assert.Throws<ArgumentNullException>(() => readers.Read(null!));
        Assert.Throws<ArgumentNullException>(() => new ByRefLoopConditionReaders(null!));
    }

    private sealed class RefusingExpressions : IStandaloneExpressionClassifier
    {
        public List<ImmutableArray<CilInstruction>> Asked { get; } = [];

        public bool IsStandalone(ImmutableArray<CilInstruction> expression)
        {
            Asked.Add(expression);
            return false;
        }
    }

    // `i = i + step` ([conv.i] for a native counter), counter local 0.
    private static (CilOperation, CilOperand)[] Rising(int step, bool native = false) => native
        ? [Load(0), Constant(step), Simple(CilOperation.ConvertNativeInt), Simple(CilOperation.Add), Store(0)]
        : [Load(0), Constant(step), Simple(CilOperation.Add), Store(0)];

    private static (CilOperation, CilOperand)[] Falling(int step, bool native = false) => native
        ? [Load(0), Constant(step), Simple(CilOperation.ConvertNativeInt), Simple(CilOperation.Subtract), Store(0)]
        : [Load(0), Constant(step), Simple(CilOperation.Subtract), Store(0)];

    // The head at 0, the body, then the condition, whose last instruction branches back to the head.
    private static ByRefLoop Loop(
        ImmutableArray<CliValueKind> locals, (CilOperation Operation, CilOperand Operand)[] body, (CilOperation Operation, CilOperand Operand)[] condition)
    {
        (CilOperation Operation, CilOperand Operand)[] code = [Simple(CilOperation.Nop), .. body, .. condition];
        var method = new CilMethodBody(Owner, 4, locals,
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))]);
        return new ByRefLoop(method, 0, 1 + body.Length, code.Length - 1, new HashSet<int> { 0 });
    }

    private static string[] Text(ImmutableArray<CilInstruction> instructions) =>
        [.. instructions.Select(static instruction => instruction.Operand switch
        {
            CilOperand.Index { Value: var index } => $"{instruction.Operation} {index}",
            CilOperand.ConstantI4 { Value: var value } => $"{instruction.Operation} {value}",
            _ => $"{instruction.Operation}",
        })];

    private static (CilOperation, CilOperand) Load(int local) => (CilOperation.LoadLocal, new CilOperand.Index(local));

    private static (CilOperation, CilOperand) Store(int local) => (CilOperation.StoreLocal, new CilOperand.Index(local));

    private static (CilOperation, CilOperand) Argument(int argument) => (CilOperation.LoadArgument, new CilOperand.Index(argument));

    private static (CilOperation, CilOperand) Constant(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static (CilOperation, CilOperand) Simple(CilOperation operation) => (operation, new CilOperand.None());

    private static (CilOperation, CilOperand) Back(CilOperation operation) => (operation, new CilOperand.BranchTarget(0));
}
