// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class ByRefTestWriterTests
{
    private static readonly CilOperand Failure = new CilOperand.BranchTarget(int.MinValue);

    // The run from i to count - 1: lowest not negative, then no address from first + lowest to the run's end is 0.
    [Fact]
    public void TestsTheRunOfTheCountersReads() => Assert.Equal(
        ["LoadLocal 0", "LoadInt32 0", "CompareLessThanSigned",
            "LoadArgument 1", "LoadLocal 0", "Subtract", "LoadInt32 -1", "Add",
            "ConvertNativeUInt", "LoadInt32 1", "ConvertNativeUInt", "Add", "LoadInt32 0", "ConvertNativeUInt",
            "LoadArgument 0", "LoadLocal 0", "Call", "ConvertNativeUInt", "Subtract", "SizeOf", "DivideUnsigned",
            "CompareGreaterThanUnsigned", "BitwiseOr", "BranchIfTrue"],
        Written(Loop(), [new(5, 7, null, 0)]));

    [Fact]
    public void TestsAFixedElementAlone() => Assert.Equal(
        ["LoadInt32 0", "ConvertNativeUInt", "LoadInt32 1", "ConvertNativeUInt", "Add", "LoadInt32 0", "ConvertNativeUInt",
            "LoadArgument 0", "LoadInt32 3", "Call", "ConvertNativeUInt", "Subtract", "SizeOf", "DivideUnsigned",
            "CompareGreaterThanUnsigned", "BitwiseOr", "BranchIfTrue"],
        Written(Loop(), [new(5, 7, null, 3, true)]));

    // An int index the read sign-extends must stay within int; one it zero-extends or a native one needs no such test.
    [Fact]
    public void TestsThatASignExtendedIndexStaysWithinInt()
    {
        var past = Written(Loop(), [new(5, 7, null, 2)]);
        Assert.Equal(["LoadLocal 0", "LoadInt32 2", "Add", "LoadInt32 0", "CompareLessThanSigned",
            "LoadArgument 1", $"LoadInt32 {int.MaxValue - 1}", "CompareGreaterThanSigned", "BitwiseOr"], past.Take(9));

        var widened = Loop(I(CilOperation.LoadArgument, 0), I(CilOperation.LoadLocal, 0), I(CilOperation.ConvertNativeUInt), Call(AddNative));
        var unsigned = Written(widened, [new(5, 8, 7, 2)]);
        Assert.DoesNotContain("CompareGreaterThanSigned", unsigned);
        Assert.Contains("ConvertNativeUInt", unsigned);

        var native = Written(Loop(), [new(5, 7, null, 2)], locals: [CliValueKind.NativeInt, CliValueKind.I4]);
        Assert.Equal(["LoadLocal 0", "LoadInt32 2", "ConvertNativeInt", "Add", "LoadInt32 0", "ConvertNativeInt"], native.Take(6));
        Assert.DoesNotContain("CompareGreaterThanSigned", native);

        var constant = Written(widened, [new(5, 8, 7, 2, true)]);
        Assert.Contains("ConvertNativeUInt", constant);
    }

    [Fact]
    public void TakesTheConditionsFailureIntoTheOneBranch()
    {
        var code = Loop();
        var written = Written(code, [new(5, 7, null, 0)],
            range: Counted(code) with { Failure = [I(CilOperation.LoadArgument, 1)] });

        Assert.Equal(["LoadArgument 1", "LoadLocal 0", "LoadInt32 0", "CompareLessThanSigned", "BitwiseOr"], written.Take(5));
        Assert.Equal("BranchIfTrue", written[^1]);
    }

    // An inner loop's reads are tested with its counter at the constant it starts at.
    [Fact]
    public void TestsAnInnerLoopsReadsFromTheCountersStart()
    {
        var code = Loop();
        var written = Written(code, [], inners: [new(Counted(code), [new(5, 7, null, 0)], 5)]);

        Assert.Equal(["LoadInt32 5", "LoadInt32 0", "CompareLessThanSigned", "LoadArgument 1", "LoadInt32 5"], written.Take(5));
        Assert.DoesNotContain("LoadLocal 0", written);
    }

    private static string[] Written(
        ImmutableArray<CilInstruction> code,
        List<ByRefRead> reads,
        List<ByRefInnerReads>? inners = null,
        ByRefLoopCondition? range = null,
        CliValueKind[]? locals = null)
    {
        List<CilInstruction> list = [];
        var condition = ((CilOperand.BranchTarget)code[2].Operand).Offset;
        new ByRefTestWriter().Write(list, Body(code, locals ?? []),
            new(3, condition, condition + 2, range ?? Counted(code), [], reads, inners ?? []), Failure);
        Assert.Same(Failure, list[^1].Operand);
        return [.. list.Select(static instruction => instruction.Operand switch
        {
            CilOperand.ConstantI4 constant => $"{instruction.Operation} {constant.Value}",
            CilOperand.Index index => $"{instruction.Operation} {index.Value}",
            _ => instruction.Operation.ToString(),
        })];
    }
}
