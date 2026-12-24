// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The reader over in-memory instruction runs: ldloc 0; nop; then the index from instruction 2, with head 1 and counter
// local 0.
public sealed class SequenceCounterIndexReaderTests
{
    private static readonly SequenceCounterIndexReader Reader = new();

    public static TheoryData<string, int, int> Counted() => new()
    {
        { "i", 2, 0 },
        { "i + 3", 2, 3 },
        { "i - 3", 2, -3 },
        { "i, nop, 3, nop, +", 2, 3 },
        { "i - (int.MinValue + 1)", 2, int.MaxValue },
    };

    [Theory]
    [MemberData(nameof(Counted))]
    public void ReadsTheCounterAndAConstant(string shape, int start, int offset) =>
        Assert.True(Read(Shape(shape)) == (start, offset), shape);

    public static TheoryData<string> Uncounted() => new()
    {
        "another local",
        "an argument",
        "a product",
        "a local for the constant",
        "int.MinValue",
        "another local and a constant",
        "a constant and the counter",
        "a sum begun before head",
    };

    [Theory]
    [MemberData(nameof(Uncounted))]
    public void LeavesOtherIndexesAlone(string shape) => Assert.True(Read(Shape(shape)) is null, shape);

    // An end before head is no index.
    [Fact]
    public void AnEndBeforeHeadIsNoIndex() =>
        Assert.Null(Reader.Read(new InstructionSequence(new CilBuilder().Local(CilOperation.LoadLocal, 0).Build()), 0, 1, 0));

    private static Func<CilBuilder, CilBuilder> Shape(string shape) => shape switch
    {
        "i" => code => code.Local(CilOperation.LoadLocal, 0),
        "i + 3" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 3).Op(CilOperation.Add),
        "i - 3" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 3).Op(CilOperation.Subtract),
        "i, nop, 3, nop, +" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.Nop).Op(CilOperation.LoadInt32, 3)
            .Op(CilOperation.Nop).Op(CilOperation.Add),
        "i - (int.MinValue + 1)" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, int.MinValue + 1)
            .Op(CilOperation.Subtract),
        "another local" => code => code.Local(CilOperation.LoadLocal, 3),
        "an argument" => code => code.Local(CilOperation.LoadArgument, 0),
        "a product" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Multiply),
        "a local for the constant" => code => code.Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 3).Op(CilOperation.Add),
        "int.MinValue" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, int.MinValue).Op(CilOperation.Subtract),
        "another local and a constant" => code => code.Local(CilOperation.LoadLocal, 3).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Add),
        "a constant and the counter" => code => code.Op(CilOperation.LoadInt32, 2).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Add),
        "a sum begun before head" => code => code.Op(CilOperation.LoadInt32, 2).Op(CilOperation.Add),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    // A sum begun before head: its counter load is instruction 0, before the loop.
    private static (int Start, int Offset)? Read(Func<CilBuilder, CilBuilder> index)
    {
        var start = new CilBuilder().Local(CilOperation.LoadLocal, 0).Op(CilOperation.Nop);
        var code = index(start).Build();
        return Reader.Read(new InstructionSequence(code), code.Length - 1, 1, 0);
    }
}
