// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Analysis.Loops.SpanLengths;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;
using static NetWasm.Compiler.Tests.Analysis.Loops.SpanLengths.SpanLengthFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.SpanLengths;

public sealed class SpanLengthsTests
{
    private static readonly CilInstruction[] Parameter = FieldsOf(ArgumentAddress(0), Span(I4), 5, 6);

    // The reference is in local 5 and the length in local 6.
    [Theory]
    [InlineData("one span")]
    [InlineData("nops between")]
    [InlineData("a branch to the first of them")]
    [InlineData("a copy")]
    [InlineData("a copy of a copy")]
    [InlineData("a swapped copy")]
    [InlineData("an array or nothing")]
    [InlineData("one of two spans")]
    [InlineData("a try elsewhere")]
    [InlineData("a list")]
    [InlineData("a copy of a list's")]
    public void ASpansLengthIsKnownByItsStores(string stored)
    {
        var method = stored switch
        {
            "one span" => Method(Parameter),
            "nops between" => Method([.. Parameter.SelectMany(static instruction => new[] { I(CilOperation.Nop), instruction })]),
            "a branch to the first of them" => Method([To(CilOperation.Branch, 1), .. Parameter]),
            "a copy" => Method([.. FieldsOf(ArgumentAddress(0), Span(I4), 1, 2), .. CopyOf(1, 2, 5, 6)]),
            "a copy of a copy" => Method([.. FieldsOf(ArgumentAddress(0), Span(I4), 1, 2), .. CopyOf(1, 2, 3, 4), .. CopyOf(3, 4, 5, 6)]),
            "a swapped copy" => Method([.. FieldsOf(ArgumentAddress(0), Span(I4), 1, 2), .. SwappedCopyOf(1, 2, 5, 6)]),
            "an array or nothing" => Method([.. Empty(5, 6), .. OfArray(Arg(0), I4, 5, 6)]),
            "one of two spans" => Method([.. Parameter, .. FieldsOfEach(LocalAddress(9), Span(U4), 5, 6)]),
            "a list" => Method(OfList(Arg(0), I4, 5, 6, 7)),
            "a copy of a list's" => Method([.. OfList(Arg(0), I4, 1, 2, 7), .. CopyOf(1, 2, 5, 6)]),
            _ => WithTry(Method(Parameter)),
        };
        var lengths = Lengths(method);

        Assert.Equal(Local(6), Shown(lengths.Of(Item(Local(5), I4))));
        Assert.Equal(Local(6), Shown(lengths.Of(Item(Local(5), U4))));
    }

    [Theory]
    [InlineData("never stored")]
    [InlineData("stored alone")]
    [InlineData("the reference stored again")]
    [InlineData("the length stored again")]
    [InlineData("another length the second time")]
    [InlineData("the reference's address taken")]
    [InlineData("the length's address taken")]
    [InlineData("a branch between the stores")]
    [InlineData("a branch to a nop between")]
    [InlineData("a branch to the last of them")]
    [InlineData("an array where an exception is caught")]
    [InlineData("a list where an exception is caught")]
    [InlineData("a list's size stored again")]
    [InlineData("a branch past a list's size")]
    [InlineData("a branch past the check of a list's size")]
    [InlineData("a copy of two spans' parts")]
    [InlineData("a copy of no span")]
    [InlineData("a copy of itself")]
    [InlineData("copies of each other")]
    public void AnyOtherReferencesLengthIsUnknown(string stored)
    {
        var method = stored switch
        {
            "never stored" => Method(I(CilOperation.Return)),
            "stored alone" => Method(Arg(0), Store(5)),
            "the reference stored again" => Method([.. Parameter, Arg(1), Store(5)]),
            "the length stored again" => Method([.. Parameter, Int(9), Store(6)]),
            "another length the second time" => Method([.. Parameter, .. FieldsOf(ArgumentAddress(1), Span(I4), 5, 7), Int(9), Store(6)]),
            "the reference's address taken" => Method([.. Parameter, LocalAddress(5)]),
            "the length's address taken" => Method([.. Parameter, LocalAddress(6)]),
            "a branch between the stores" => Method([.. Parameter, To(CilOperation.Branch, 4)]),
            "a branch to a nop between" => Method([.. Parameter[..4], I(CilOperation.Nop), .. Parameter[4..], To(CilOperation.Branch, 4)]),
            "a branch to the last of them" => Method([.. Parameter, To(CilOperation.Branch, 5)]),
            "an array where an exception is caught" => WithTry(Method(OfArray(Arg(0), I4, 5, 6))),
            "a list where an exception is caught" => WithTry(Method(OfList(Arg(0), I4, 5, 6, 7))),
            "a list's size stored again" => Method([.. OfList(Arg(0), I4, 5, 6, 7), Int(9), Store(6)]),
            "a branch past a list's size" => Method([.. OfList(Arg(0), I4, 5, 6, 7), To(CilOperation.Branch, 1)]),
            "a branch past the check of a list's size" => Method([.. OfList(Arg(0), I4, 5, 6, 7), To(CilOperation.Branch, 12)]),
            "a copy of two spans' parts" => Method([.. FieldsOf(ArgumentAddress(0), Span(I4), 1, 2), .. FieldsOf(ArgumentAddress(1), Span(I4), 3, 4), .. CopyOf(1, 4, 5, 6)]),
            "a copy of no span" => Method([Arg(0), Store(1), Arg(1), Store(2), .. CopyOf(1, 2, 5, 6)]),
            "a copy of itself" => Method(CopyOf(5, 6, 5, 6)),
            _ => Method([.. CopyOf(5, 6, 1, 2), .. CopyOf(1, 2, 5, 6)]),
        };

        Assert.Null(Lengths(method).Of(Item(Local(5), I4)));
    }

    // The length counts elements of the span's type.
    [Fact]
    public void ASpansLengthIsNoOtherSizesCount()
    {
        var one = Lengths(Method(Parameter));
        var copied = Lengths(Method([.. FieldsOf(ArgumentAddress(0), Span(I4), 1, 2), .. CopyOf(1, 2, 5, 6)]));
        var either = Lengths(Method([.. Parameter, .. FieldsOf(ArgumentAddress(1), Span(I8), 5, 6)]));

        Assert.Null(one.Of(Item(Local(5), I8)));
        Assert.Null(one.Of(Item(Local(5), F4)));
        Assert.Null(copied.Of(Item(Local(5), I8)));
        Assert.Null(either.Of(Item(Local(5), I4)));
        Assert.Null(either.Of(Item(Local(5), I8)));
    }

    [Fact]
    public void AnArgumentIsNoSpansReference() => Assert.Null(Lengths(Method(Parameter)).Of(Item(Arg(5), I4)));

    private static ISpanLengths Lengths(CilMethodBody method) =>
        new SpanLengthsFactory(new SpanStoreReader(new OperandCalledMethods()), new AddressTakenVariableFinder()).Create(method);

    private static Element Item(CilInstruction reference, CliTypeIdentity type) => new(reference, 0, type, Span: new(I(CilOperation.Call), null));

    private static CilInstruction? Shown(CilInstruction? load) => load is { } found ? found with { Offset = 0, NextOffset = 0 } : null;

    private static CilMethodBody WithTry(CilMethodBody method) =>
        method with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] };
}
