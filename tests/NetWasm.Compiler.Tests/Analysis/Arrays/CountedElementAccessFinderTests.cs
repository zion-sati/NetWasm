// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The finder over in-memory bodies: which element accesses index an array in a local or argument at an int local plus a
// constant, and where each part of them is.
public sealed class CountedElementAccessFinderTests
{
    [Fact]
    public void FindsEachAccessAtTheCounterPlusAConstant()
    {
        var code = new CilBuilder()
            // a[i]
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadArrayElement, Element)
            .Op(CilOperation.Pop)
            // a[i + 1]
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop)
            // b[i - 2] = 7
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Subtract)
            .Op(CilOperation.LoadInt32, 7).Op(CilOperation.StoreArrayElement, Element)
            // ref a[3 + i]
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 3).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Add)
            .Op(CilOperation.LoadArrayElementAddress, Element).Op(CilOperation.Pop)
            .Return().Build();

        var found = Find(code);

        Assert.Equal(
            [
                new CountedElementAccess(2, 0, 1, 1, 0, 0, IntType),
                new CountedElementAccess(8, 4, 5, 7, 0, 1, IntType),
                new CountedElementAccess(15, 10, 11, 13, 0, -2, IntType),
                new CountedElementAccess(20, 16, 18, 19, 0, 3, IntType),
            ],
            found);
    }

    public static TheoryData<string, ImmutableArray<CilInstruction>> OtherAccesses() => new()
    {
        { "an index the counter times a constant", Read(code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Multiply)).Build() },
        { "an argument for an index", Read(code => code.Local(CilOperation.LoadArgument, 1)).Build() },
        { "a checked sum", Read(code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.AddChecked)).Build() },
        { "a constant less the counter", Read(code => code.Op(CilOperation.LoadInt32, 9).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Subtract)).Build() },
        { "two counters", Read(code => code.Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadLocal, 2).Op(CilOperation.Add)).Build() },
        { "an offset too large", Read(code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, CountedIndexReader.MaximumOffset + 1).Op(CilOperation.Add)).Build() },
        { "a long counter", Read(code => code.Local(CilOperation.LoadLocal, 4).Op(CilOperation.ConvertInt32)).Build() },
        { "an index read twice", Read(code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.Duplicate).Local(CilOperation.StoreLocal, 2)).Build() },
        { "an array of no declared array type", new CilBuilder().Local(CilOperation.LoadLocal, 3).Op(CilOperation.CastClass, new CilOperand.TypeIdentity(Ints))
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build() },
    };

    [Theory]
    [MemberData(nameof(OtherAccesses))]
    public void LeavesOtherAccessesAlone(string shape, ImmutableArray<CilInstruction> code) =>
        Assert.True(Find(code).IsEmpty, shape);

    // The element type is the element reader's answer for the array's load; the index is the index reader's.
    [Fact]
    public void TakesTheElementAndIndexFromItsReaders()
    {
        var code = new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build();
        var flow = Validate(Body(code));
        var values = new StackValueOriginAnalysis().Analyze(flow);
        var elements = new Elements(LongType);

        var found = new CountedElementAccessFinder(new FixedIndex(new CountedIndex(1, 2, 5)), elements).Find(flow, values);

        Assert.Equal([new CountedElementAccess(2, 0, 1, 1, 2, 5, LongType)], found);
        Assert.Equal(CilOperation.LoadArgument, Assert.Single(elements.Loads).Operation);
        Assert.Empty(new CountedElementAccessFinder(new FixedIndex(new CountedIndex(1, 2, 5)), new Elements(null)).Find(flow, values));
        Assert.Empty(new CountedElementAccessFinder(new FixedIndex(null), elements).Find(flow, values));
    }

    // An index the reader reports is kept only when its counter is an int local and its load follows the array's.
    [Theory]
    [InlineData("a long counter", 1, 4)]
    [InlineData("a counter loaded with the array", 0, 2)]
    public void KeepsOnlyAnIntCounterLoadedAfterTheArray(string shape, int load, int counter)
    {
        var code = new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return().Build();
        var flow = Validate(Body(code));
        var found = new CountedElementAccessFinder(new FixedIndex(new CountedIndex(load, counter, 0)), new Elements(IntType))
            .Find(flow, new StackValueOriginAnalysis().Analyze(flow));
        Assert.True(found.IsEmpty, shape);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new CountedElementAccessFinder(null!, new Elements(IntType)));
        Assert.Throws<ArgumentNullException>(() => new CountedElementAccessFinder(new FixedIndex(null), null!));
    }

    [Fact]
    public void RejectsMissingInput()
    {
        var flow = Validate(Body(new CilBuilder().Return().Build()));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, new StackValueOriginAnalysis().Analyze(flow)));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(flow, null!));
    }

    private static CountedElementAccessFinder Finder() =>
        new(new CountedIndexReader(), new SlotArrayElementTypeReader(new SlotDeclaredTypeReader(new ArgumentTypeReader())));

    private sealed class FixedIndex(CountedIndex? index) : ICountedIndexReader
    {
        public CountedIndex? Read(ImmutableArray<CilInstruction> instructions, StackValueOrigins values,
            NetWasm.Compiler.ControlFlow.ValidatedControlFlowGraph controlFlow, int end) => index;
    }

    private sealed class Elements(CliTypeIdentity? element) : ISlotArrayElementTypeReader
    {
        public List<CilInstruction> Loads { get; } = [];

        public CliTypeIdentity? Read(CilMethodBody body, CilInstruction load)
        {
            Loads.Add(load);
            return element;
        }
    }

    // a[index]; pop; ret.
    private static CilBuilder Read(Func<CilBuilder, CilBuilder> index) =>
        index(new CilBuilder().Local(CilOperation.LoadArgument, 0)).Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop).Return();

    private static ImmutableArray<CountedElementAccess> Find(ImmutableArray<CilInstruction> code)
    {
        var flow = Validate(Body(code));
        return Finder().Find(flow, new StackValueOriginAnalysis().Analyze(flow));
    }
}
