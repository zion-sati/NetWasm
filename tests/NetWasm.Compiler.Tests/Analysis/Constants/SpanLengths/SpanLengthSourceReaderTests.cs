// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants.SpanLengths;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.SpanLengths;

using static ConstantRewriteTestSupport;

// The ways C# makes a span whose length is known where it is pushed. Each case that is not one differs from the shape in
// one instruction, so dropping any of a reader's conditions fails a case here.
public sealed class SpanLengthSourceReaderTests
{
    private static readonly AssemblyIdentity Core = new("NetWasm.CoreLib");
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Span = SpanOf(Core);

    [Theory]
    [InlineData("shape", 0)]
    [InlineData("nops", 0)]
    [InlineData("another local", null)]
    [InlineData("another type", null)]
    [InlineData("another operation", null)]
    [InlineData("not a load", null)]
    [InlineData("no address", null)]
    [InlineData("nothing before", null)]
    public void ALocalInitializedToDefaultAndLoadedIsEmpty(string shape, int? length)
    {
        var address = Local(0, CilOperation.LoadLocalAddress, 4);
        var initialize = Instruction(1, CilOperation.InitializeObject, new CilOperand.TypeIdentity(shape == "another type" ? SpanOf(new("Program")) : Span));
        var load = Local(3, CilOperation.LoadLocal, 4);
        ImmutableArray<CilInstruction> block = shape switch
        {
            "nops" => [address, Nop, initialize, Nop, load],
            "another local" => [address, initialize, Local(3, CilOperation.LoadLocal, 5)],
            "another operation" => [address, Instruction(1, CilOperation.LoadObject, initialize.Operand), load],
            "not a load" => [address, initialize, Local(3, CilOperation.LoadLocalAddress, 4)],
            "no address" => [Local(0, CilOperation.LoadLocal, 4), initialize, load],
            "nothing before" => [initialize, load],
            _ => [address, initialize, load],
        };

        Assert.Equal(Source(0, length), new DefaultSpanReader().Read(block, block.Length - 1, null));
    }

    [Theory]
    [InlineData("shape", 3)]
    [InlineData("nops", 3)]
    [InlineData("another local", null)]
    [InlineData("another field", null)]
    [InlineData("another type", null)]
    [InlineData("another store", null)]
    [InlineData("unknown length", null)]
    [InlineData("stored between", null)]
    [InlineData("not a load", null)]
    [InlineData("no address", null)]
    [InlineData("nothing before", null)]
    public void ALocalWhoseLengthIsStoredJustBeforeItsLoadHasThatLength(string shape, int? length)
    {
        var address = Local(0, CilOperation.LoadLocalAddress, 4);
        var value = Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(3));
        var store = Store(shape == "another field" ? "_reference" : "_length", shape == "another type" ? SpanOf(new("Program")) : Span);
        var load = Local(5, CilOperation.LoadLocal, 4);
        ImmutableArray<CilInstruction> block = shape switch
        {
            "nops" => [address, Nop, value, Nop, store, Nop, load],
            "another local" => [address, value, store, Local(5, CilOperation.LoadLocal, 5)],
            "another store" => [address, value, Instruction(2, CilOperation.LoadField, store.Operand), load],
            "unknown length" => [address, Local(1, CilOperation.LoadLocal, 1), store, load],
            // Something else stores to the span after its length: a slice, a reassignment or a call that takes its address.
            "stored between" => [address, value, store, address, Instruction(3, CilOperation.Call), load],
            "not a load" => [address, value, store, Local(5, CilOperation.LoadLocalAddress, 4)],
            "no address" => [Local(0, CilOperation.LoadLocal, 4), value, store, load],
            "nothing before" => [value, store, load],
            _ => [address, value, store, load],
        };

        Assert.Equal(Source(0, length), new AssembledSpanReader().Read(block, block.Length - 1, null));
    }

    [Theory]
    [InlineData("get_Empty", CilOperation.Call, true, 0)]
    [InlineData("get_Length", CilOperation.Call, true, null)]
    [InlineData("get_Empty", CilOperation.LoadFunction, true, null)]
    [InlineData("get_Empty", CilOperation.Call, false, null)]
    public void TheEmptyPropertyIsEmpty(string name, CilOperation operation, bool span, int? length)
    {
        var target = Called(name, span ? Span : SpanOf(new("Program")));
        var reader = new EmptySpanPropertyReader();

        Assert.Equal(Source(0, length), reader.Read([Instruction(0, operation)], 0, target));
        Assert.Null(reader.Read([Instruction(0, operation)], 0, null));
    }

    [Theory]
    [InlineData("", "op_Implicit", CilOperation.Call, true, 0)]
    [InlineData("x", "op_Implicit", CilOperation.Call, true, null)]
    [InlineData(null, "op_Implicit", CilOperation.Call, true, null)]
    [InlineData("", "ToString", CilOperation.Call, true, null)]
    [InlineData("", "op_Implicit", CilOperation.LoadFunction, true, null)]
    [InlineData("", "op_Implicit", CilOperation.Call, false, null)]
    public void OnlyTheEmptyLiteralConvertedIsEmpty(string? literal, string name, CilOperation operation, bool span, int? length)
    {
        var target = Called(name, span ? Span : SpanOf(new("Program")));
        var pushed = literal is null ? Instruction(0, CilOperation.LoadNull) : Instruction(0, CilOperation.LoadString, new CilOperand.UserString(literal));
        var reader = new EmptyStringSpanReader();

        Assert.Equal(Source(1, length), reader.Read([pushed, Nop, Instruction(1, operation)], 2, target));
        Assert.Null(reader.Read([pushed, Instruction(1, operation)], 1, null));
        Assert.Null(reader.Read([Instruction(1, operation)], 0, target));
    }

    [Fact]
    public void AViewOfConstantDataHasItsElementCount()
    {
        var field = (CilOperand.FieldInstance)Store("data", Span).Operand;
        var data = new CilOperand.ReadOnlySpanData(field.Value, Span, Text, 3);
        var reader = new ConstantDataSpanReader();

        Assert.Equal(new SpanLengthSource(0, 3), reader.Read([Nop, Instruction(1, CilOperation.CreateReadOnlySpanFromRva, data)], 1, null));
        Assert.Null(reader.Read([Instruction(1, CilOperation.CreateReadOnlySpanFromRva)], 0, null));
        Assert.Null(reader.Read([Instruction(1, CilOperation.LoadFieldToken, data)], 0, null));
    }

    [Fact]
    public void TheFirstReaderThatKnowsTheLengthAnswers()
    {
        var known = new SpanLengthSource(0, 3);

        Assert.Equal(known, new SpanLengthSourceReaders([new Fixed(null), new Fixed(known), new Fixed(new(1, 4))]).Read([Nop], 0, null));
        Assert.Null(new SpanLengthSourceReaders([new Fixed(null)]).Read([Nop], 0, null));
        Assert.Throws<ArgumentNullException>(() => new SpanLengthSourceReaders(null!));
    }

    private static CilInstruction Nop => Instruction(9, CilOperation.Nop);

    private static SpanLengthSource? Source(int pops, int? length) => length is { } known ? new(pops, known) : null;

    private static CilInstruction Local(int offset, CilOperation operation, int local) => Instruction(offset, operation, new CilOperand.Index(local));

    private static CliTypeIdentity SpanOf(AssemblyIdentity assembly) => CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(assembly, "System", "ReadOnlySpan`1", true), [Text]);

    private static MethodInstanceModel Called(string name, CliTypeIdentity type)
    {
        var method = Method(9) with { DeclaringType = type };
        return method with { Definition = method.Definition with { Name = name } };
    }

    private static CilInstruction Store(string name, CliTypeIdentity type) => Instruction(2, CilOperation.StoreField, new CilOperand.FieldInstance(
        new FieldInstanceModel(new FieldDefinitionModel(new(Core, 0x04000001), new(Core, 0x02000001), name, CliValueKind.I4, false), type,
            CliTypeIdentity.Primitive("i4", CliValueKind.I4))));

    private sealed class Fixed(SpanLengthSource? source) : ISpanLengthSourceReader
    {
        public SpanLengthSource? Read(ImmutableArray<CilInstruction> block, int position, MethodInstanceModel? target) => source;
    }
}
