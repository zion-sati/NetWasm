// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The reader over in-memory bodies of the form a[index]; pop; ret: which index the value just before the access is.
public sealed class CountedIndexReaderTests
{
    public static TheoryData<string, int, int, int> Counted() => new()
    {
        { "i", 1, 0, 0 },
        { "i + 1", 1, 0, 1 },
        { "i - 2", 1, 2, -2 },
        { "3 + i", 2, 0, 3 },
        { "i + the largest offset", 1, 0, CountedIndexReader.MaximumOffset },
        { "i - the largest offset", 1, 0, -CountedIndexReader.MaximumOffset },
        { "i + -the largest offset", 1, 0, -CountedIndexReader.MaximumOffset },
    };

    [Theory]
    [MemberData(nameof(Counted))]
    public void ReadsACounterPlusAConstant(string shape, int load, int counter, int offset) =>
        Assert.True(Read(Shape(shape)) == new CountedIndex(load, counter, offset), shape);

    public static TheoryData<string> Uncounted() => new()
    {
        "an argument",
        "a constant",
        "a product",
        "a checked sum",
        "a constant less the counter",
        "two counters",
        "two constants",
        "an offset past the largest",
        "an offset below the smallest",
        "a converted long",
        "a sum read twice",
    };

    [Theory]
    [MemberData(nameof(Uncounted))]
    public void LeavesOtherValuesAlone(string shape) => Assert.True(Read(Shape(shape)) is null, shape);

    // A sum's operands the analysis cannot trace to one instruction each are no counted index: here the left one
    // comes from either arm of a branch.
    [Fact]
    public void ASumOfAMergedValueIsNoIndex()
    {
        var code = new CilBuilder().Local(CilOperation.LoadArgument, 0)
            .Local(CilOperation.LoadArgument, 1).Branch(CilOperation.BranchIfTrue, "other")
            .Local(CilOperation.LoadLocal, 0).Branch(CilOperation.Branch, "join")
            .Label("other").Local(CilOperation.LoadLocal, 2)
            .Label("join").Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build();
        Assert.Null(ReadAt(code, code.Length - 4));
    }

    private static Func<CilBuilder, CilBuilder> Shape(string shape) => shape switch
    {
        "i" => code => code.Local(CilOperation.LoadLocal, 0),
        "i + 1" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add),
        "i - 2" => code => code.Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Subtract),
        "3 + i" => code => code.Op(CilOperation.LoadInt32, 3).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Add),
        "i + the largest offset" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, CountedIndexReader.MaximumOffset)
            .Op(CilOperation.Add),
        "i - the largest offset" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, CountedIndexReader.MaximumOffset)
            .Op(CilOperation.Subtract),
        "i + -the largest offset" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, -CountedIndexReader.MaximumOffset)
            .Op(CilOperation.Add),
        "an argument" => code => code.Local(CilOperation.LoadArgument, 1),
        "a constant" => code => code.Op(CilOperation.LoadInt32, 4),
        "a product" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Multiply),
        "a checked sum" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.AddChecked),
        "a constant less the counter" => code => code.Op(CilOperation.LoadInt32, 9).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Subtract),
        "two counters" => code => code.Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 2).Op(CilOperation.Add),
        "two constants" => code => code.Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Add),
        "an offset past the largest" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, CountedIndexReader.MaximumOffset + 1)
            .Op(CilOperation.Add),
        "an offset below the smallest" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, -CountedIndexReader.MaximumOffset - 1)
            .Op(CilOperation.Add),
        "a converted long" => code => code.Local(CilOperation.LoadLocal, 4).Op(CilOperation.ConvertInt32),
        "a sum read twice" => code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.Duplicate).Op(CilOperation.Add),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    // a[index]; pop; ret: the index ends just before the access.
    private static CountedIndex? Read(Func<CilBuilder, CilBuilder> index)
    {
        var code = index(new CilBuilder().Local(CilOperation.LoadArgument, 0))
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build();
        return ReadAt(code, code.Length - 4);
    }

    private static CountedIndex? ReadAt(ImmutableArray<CilInstruction> code, int end)
    {
        var flow = Validate(Body(code));
        return new CountedIndexReader().Read(code, new StackValueOriginAnalysis().Analyze(flow), flow, end);
    }
}
