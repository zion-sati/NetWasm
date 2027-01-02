// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.SpanLengths;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;
using static NetWasm.Compiler.Tests.Analysis.Loops.SpanLengths.SpanLengthFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.SpanLengths;

public sealed class SpanStoreReaderTests
{
    private readonly SpanStoreReader _reader = new(new OperandCalledMethods());

    // Each stores the reference in local 5 and the length in local 6, behind two other instructions.
    [Theory]
    [InlineData("an argument's fields", "i4", false, 6)]
    [InlineData("a writable span's fields", "i4", false, 6)]
    [InlineData("a local's fields", "i8", false, 6)]
    [InlineData("a copy", null, false, 4)]
    [InlineData("a swapped copy", null, false, 4)]
    [InlineData("an array's start and length", "f4", true, 7)]
    [InlineData("an array local's start and length", "f4", true, 7)]
    [InlineData("a list's array and size", "i8", true, 15)]
    [InlineData("a list local's array and size", "i4", true, 15)]
    [InlineData("nothing", null, false, 4)]
    public void ASpansTwoStoresAreRead(string stored, string? type, bool mayThrow, int size)
    {
        CilInstruction[] code = stored switch
        {
            "an argument's fields" => FieldsOf(ArgumentAddress(0), Span(I4), 5, 6),
            "a writable span's fields" => FieldsOf(ArgumentAddress(0), Span(I4, "Span`1"), 5, 6),
            "a local's fields" => FieldsOfEach(LocalAddress(2), Span(I8), 5, 6),
            "a copy" => CopyOf(3, 4, 5, 6),
            "a swapped copy" => SwappedCopyOf(3, 4, 5, 6),
            "an array's start and length" => OfArray(Arg(1), F4, 5, 6),
            "an array local's start and length" => OfArray(Local(1), F4, 5, 6),
            "a list's array and size" => OfList(Arg(0), I8, 5, 6, 7, before: 2),
            "a list local's array and size" => OfList(Local(2), I4, 5, 6, 7, before: 2),
            _ => Empty(5, 6),
        };

        var store = Read([.. ((CilInstruction[])[Int(1), Store(0), .. code, I(CilOperation.Return)]).Select(static (instruction, index) => instruction with { Offset = index })]);

        Assert.NotNull(store);
        Assert.Equal(6, store.Length);
        Assert.Equal(type, store.Type?.CanonicalName.Split(':')[^1]);
        Assert.Equal(mayThrow, store.MayThrow);
        Assert.Equal(stored.EndsWith("copy", StringComparison.Ordinal) ? (3, 4) : null, store.Copied);
        Assert.Equal(code[^size..], store.Code.Select(static instruction => instruction with { Offset = 0 }));
    }

    // One instruction of a list's array and size is another: at its place, what it becomes.
    [Theory]
    [InlineData(0, "another size is stored")]
    [InlineData(1, "the list is made")]
    [InlineData(3, "another array is stored")]
    [InlineData(4, "another size is compared")]
    [InlineData(5, "another array's length is compared")]
    [InlineData(8, "the size may be more")]
    [InlineData(8, "the size may be more where the test goes on")]
    [InlineData(8, "the test goes past the array")]
    [InlineData(11, "the code goes on")]
    [InlineData(12, "another array's start is taken")]
    [InlineData(13, "another method's result is taken")]
    public void AListsSizeThatIsNotCheckedIsNoSpans(int at, string becomes)
    {
        var code = OfList(Arg(0), I4, 5, 6, 7);
        code[at] = becomes switch
        {
            "another size is stored" or "another array is stored" => Store(8),
            "the list is made" => I(CilOperation.LoadNull),
            "another size is compared" or "another array's length is compared" or "another array's start is taken" => Local(8),
            "the size may be more" => To(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 12),
            "the size may be more where the test goes on" => To(CilOperation.BranchIfLessThanOrEqualUnsigned, 11),
            "the test goes past the array" => To(CilOperation.BranchIfLessThanOrEqualUnsigned, 13),
            "the code goes on" => I(CilOperation.Pop),
            _ => ArrayStart(I4, name: "Other"),
        };

        Assert.Null(Read([.. code.Append(I(CilOperation.Return)).Select(static (instruction, index) => instruction with { Offset = index })]));
    }

    // The code before it may be cut off, and a nop may be left in front of where the test goes.
    [Fact]
    public void AListsSizeIsReadAsAWholeAndUpToANop()
    {
        var code = OfList(Arg(0), I4, 5, 6, 7).Select(static (instruction, index) => instruction with { Offset = index < 12 ? index : index + 1 }).ToArray();

        Assert.NotNull(Read(code));
        Assert.Null(Read(code[1..]));
    }

    [Theory]
    [InlineData("the length is not stored")]
    [InlineData("the length comes later")]
    [InlineData("the length of another span")]
    [InlineData("the length of a span of another type")]
    [InlineData("the length of another span, from its own address")]
    [InlineData("the length of an argument's span, of the local's number")]
    [InlineData("the length twice")]
    [InlineData("the fields the other way round")]
    [InlineData("the span itself")]
    [InlineData("another struct's fields")]
    [InlineData("a program's own span")]
    [InlineData("a static field")]
    [InlineData("a plain struct's fields")]
    [InlineData("a field of no type yet")]
    [InlineData("an address nothing is read from")]
    [InlineData("another array's length")]
    [InlineData("an array it makes")]
    [InlineData("an array's length as a native integer")]
    [InlineData("another method of the array")]
    [InlineData("a method of another type")]
    [InlineData("a call through a pointer")]
    [InlineData("a constant length")]
    [InlineData("a part")]
    [InlineData("nothing and 1")]
    [InlineData("a pointer and a local")]
    [InlineData("an argument")]
    [InlineData("a copy with an argument for a length")]
    [InlineData("a swapped copy of an argument")]
    [InlineData("a swapped copy with a constant length")]
    [InlineData("a swapped copy with something between")]
    [InlineData("the end of a swapped copy")]
    public void AnythingElseIsNoSpan(string stored)
    {
        var own = Span(I4, assembly: new("fixture"));
        CilInstruction[] code = stored switch
        {
            "the length is not stored" => FieldsOf(ArgumentAddress(0), Span(I4), 5, 6)[..5],
            "the length comes later" => [Local(3), Store(5), Local(4), Local(4), Local(4), Local(4), Store(6)],
            "the length of another span" => [LocalAddress(2), Field(Span(I4), "_reference"), Store(5), LocalAddress(3), Field(Span(I4), "_length"), Store(6)],
            "the length of a span of another type" =>
                [LocalAddress(2), I(CilOperation.Duplicate), Field(Span(I4), "_reference"), Store(5), Field(Span(I8), "_length"), Store(6)],
            "the length of another span, from its own address" =>
                [LocalAddress(2), Field(Span(I4), "_reference"), Store(5), LocalAddress(2), Field(Span(I8), "_length"), Store(6)],
            "the length of an argument's span, of the local's number" =>
                [LocalAddress(2), Field(Span(I4), "_reference"), Store(5), ArgumentAddress(2), Field(Span(I4), "_length"), Store(6)],
            "the length twice" => [LocalAddress(2), Field(Span(I4), "_length"), Store(5), LocalAddress(2), Field(Span(I4), "_length"), Store(6)],
            "the fields the other way round" => [LocalAddress(2), I(CilOperation.Duplicate), Field(Span(I4), "_length"), Store(5), Field(Span(I4), "_reference"), Store(6)],
            "the span itself" => [Local(2), I(CilOperation.Duplicate), Field(Span(I4), "_reference"), Store(5), Field(Span(I4), "_length"), Store(6)],
            "another struct's fields" => FieldsOf(ArgumentAddress(0), Span(I4, "Memory`1"), 5, 6),
            "a program's own span" => FieldsOfEach(ArgumentAddress(0), own, 5, 6),
            "a static field" =>
                [LocalAddress(2), Field(Span(I4), "_reference") with { Operation = CilOperation.LoadStaticField }, Store(5), LocalAddress(2), Field(Span(I4), "_length"), Store(6)],
            "a plain struct's fields" => FieldsOf(ArgumentAddress(0), CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "Range", isValueType: true), 5, 6),
            "a field of no type yet" => [LocalAddress(2), I(CilOperation.LoadField), Store(5), LocalAddress(2), Field(Span(I4), "_length"), Store(6)],
            "an address nothing is read from" => [LocalAddress(2), Local(3), Store(5), Int(3), Store(6)],
            "another array's length" => [Arg(0), ArrayStart(I4), Store(5), Arg(1), I(CilOperation.LoadArrayLength), I(CilOperation.ConvertInt32), Store(6)],
            "an array it makes" =>
                [I(CilOperation.LoadNull), ArrayStart(I4), Store(5), I(CilOperation.LoadNull), I(CilOperation.LoadArrayLength), I(CilOperation.ConvertInt32), Store(6)],
            "an array's length as a native integer" => [Arg(0), ArrayStart(I4), Store(5), Arg(0), I(CilOperation.LoadArrayLength), I(CilOperation.ConvertNativeInt), Store(6)],
            "another method of the array" =>
                [Arg(0), ArrayStart(I4, name: "Other"), Store(5), Arg(0), I(CilOperation.LoadArrayLength), I(CilOperation.ConvertInt32), Store(6)],
            "a method of another type" => [Arg(0), ArrayStart(I4, type: "Other"), Store(5), Arg(0), I(CilOperation.LoadArrayLength), I(CilOperation.ConvertInt32), Store(6)],
            "a call through a pointer" => [Arg(0), I(CilOperation.CallIndirect), Store(5), Arg(0), I(CilOperation.LoadArrayLength), I(CilOperation.ConvertInt32), Store(6)],
            "a constant length" => [Local(3), Store(5), Int(64), Store(6)],
            "a part" => [Local(3), Store(5), Local(4), Int(1), I(CilOperation.Subtract), Store(6)],
            "nothing and 1" => [Int(0), I(CilOperation.ConvertNativeInt), Store(5), Int(1), Store(6)],
            "a pointer and a local" => [Int(0), I(CilOperation.ConvertNativeInt), Store(5), Local(4), Store(6)],
            "an argument" => [Arg(0), Store(5), Local(4), Store(6)],
            "a copy with an argument for a length" => [Local(3), Store(5), Arg(1), Store(6)],
            "a swapped copy of an argument" => [Arg(3), Local(4), Store(6), Store(5)],
            "a swapped copy with a constant length" => [Local(3), Int(4), Store(6), Store(5)],
            "a swapped copy with something between" => [Local(3), Local(4), I(CilOperation.Duplicate), Store(5)],
            _ => [Local(4), Store(6), Store(5)],
        };

        Assert.Null(Read([.. code, I(CilOperation.Return)]));
    }

    private SpanStore? Read(CilInstruction[] code) => _reader.Read(code, Array.FindIndex(code, static instruction => instruction with { Offset = 0 } == Store(5)));
}
