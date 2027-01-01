// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.SpanParameters;

// The reads a span parameter's address leaves it as its caller passed it: Length or IsEmpty, one field load,
// or the scalarized copy (ldarga; dup; ldfld; stloc; ldfld), which reads _length first or second; scalar replacement
// writes _reference first, so a copy that reads _length first, or reads it in neither load, is IL the compiler does
// not write. Nops between the instructions do not matter.
public sealed class SpanParameterReadTests
{
    private static readonly AssemblyIdentity Core = new("NetWasm.CoreLib");
    private static readonly CliTypeIdentity Char = CliTypeIdentity.Primitive("char", CliValueKind.I4);
    private static readonly CliTypeIdentity Span = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Core, "System", "ReadOnlySpan`1", true), [Char]);
    private static readonly CliTypeIdentity WritableSpan = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Core, "System", "Span`1", true), [Char]);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(new("Program"), "System", "Memory", true);

    [Theory]
    [InlineData("_reference", "_length", 4)]
    [InlineData("_length", "_reference", 2)]
    [InlineData("_reference", "_reference", null)]
    public void AScalarizedCopyReadsItsLengthFromTheLoadThatNamesIt(string first, string second, int? expected)
    {
        ImmutableArray<CilInstruction> instructions =
        [
            Instruction(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Duplicate),
            Instruction(2, CilOperation.LoadField, Field(first)),
            Instruction(3, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Instruction(4, CilOperation.LoadField, Field(second)),
            Instruction(5, CilOperation.Return),
        ];

        Assert.Equal(expected, new SpanFieldReadReader().Read(instructions, 0).LengthLoad);
    }

    [Fact]
    public void ADuplicateThatFeedsAnythingElseReadsNoLength()
    {
        ImmutableArray<CilInstruction> instructions =
        [
            Instruction(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Duplicate),
            Instruction(2, CilOperation.Call, new CilOperand.MethodInstance(Method("Slice", Span))),
        ];

        Assert.Null(new SpanFieldReadReader().Read(instructions, 0).LengthLoad);
    }

    [Theory]
    [InlineData(false, "_length", 1)]
    [InlineData(true, "_length", 2)]
    [InlineData(false, "_reference", null)]
    public void ALengthLoadDirectlyAfterTheAddressIsTheLengthLoad(bool nopBetween, string field, int? expected)
    {
        var load = Instruction(1 + (nopBetween ? 1 : 0), CilOperation.LoadField, Field(field));
        ImmutableArray<CilInstruction> instructions = nopBetween
            ? [Instruction(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), Instruction(1, CilOperation.Nop), load]
            : [Instruction(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), load];

        Assert.Equal(expected, new SpanFieldReadReader().Read(instructions, 0).LengthLoad);
    }

    [Theory]
    [InlineData("get_Length", false, "get_Length")]
    [InlineData("get_IsEmpty", false, "get_IsEmpty")]
    [InlineData("get_Length", true, "get_Length")]
    [InlineData("get_Item", false, null)]
    public void ThePropertyTheCallAfterTheAddressReadsIsLengthOrIsEmpty(string name, bool writable, string? expected)
    {
        ImmutableArray<CilInstruction> instructions =
        [
            Instruction(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Nop),
            Instruction(2, CilOperation.Call, new CilOperand.MethodInstance(Method(name, writable ? WritableSpan : Span))),
        ];

        Assert.Equal(expected, new SpanPropertyReadReader(new Calls()).Read(instructions, 0));
    }

    [Fact]
    public void ALengthPropertyOfAnotherTypeOrNoCallIsNotAPropertyOfTheSpan()
    {
        ImmutableArray<CilInstruction> another =
        [
            Instruction(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Method("get_Length", Other))),
        ];
        ImmutableArray<CilInstruction> noCall =
        [
            Instruction(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
            Instruction(1, CilOperation.Return),
        ];

        Assert.Null(new SpanPropertyReadReader(new Calls()).Read(another, 0));
        Assert.Null(new SpanPropertyReadReader(new Calls()).Read(noCall, 0));
    }

    [Theory]
    [InlineData("property", true)]
    [InlineData("field", true)]
    [InlineData("writable field", true)]
    [InlineData("field of another struct", true)]
    [InlineData("nothing", false)]
    [InlineData("scalarized", true)]
    [InlineData("call", false)]
    [InlineData("return", false)]
    public void AnAddressIsOnlyReadFromByAFieldLoadASpansPropertyOrItsScalarizedCopy(string shape, bool readsOnly)
    {
        var load = new CilOperand.Index(0);
        ImmutableArray<CilInstruction> instructions = shape switch
        {
            "property" => [Instruction(0, CilOperation.LoadArgumentAddress, load),
                Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Method("get_IsEmpty", Span)))],
            "field" => [Instruction(0, CilOperation.LoadArgumentAddress, load),
                Instruction(1, CilOperation.LoadField, Field("_reference"))],
            "writable field" => [Instruction(0, CilOperation.LoadArgumentAddress, load),
                Instruction(1, CilOperation.LoadField, Field("_reference", WritableSpan))],
            "field of another struct" => [Instruction(0, CilOperation.LoadArgumentAddress, load), Instruction(1, CilOperation.Nop),
                Instruction(2, CilOperation.LoadField, Field("_object", Other))],
            "nothing" => [Instruction(0, CilOperation.LoadArgumentAddress, load), Instruction(1, CilOperation.Duplicate)],
            "scalarized" => [Instruction(0, CilOperation.LoadArgumentAddress, load), Instruction(1, CilOperation.Duplicate),
                Instruction(2, CilOperation.LoadField, Field("_reference")), Instruction(3, CilOperation.StoreLocal, load),
                Instruction(4, CilOperation.LoadField, Field("_length"))],
            "call" => [Instruction(0, CilOperation.LoadArgumentAddress, load),
                Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Method("Slice", Span)))],
            _ => [Instruction(0, CilOperation.LoadArgumentAddress, load), Instruction(1, CilOperation.Return)],
        };

        Assert.Equal(readsOnly, new ParameterAddressReadDecider(new SpanPropertyReadReader(new Calls()), new ParameterFieldLoadReader()).ReadsOnly(instructions, 0));
    }

    // Either of CoreLib's spans, of any element; not a type of the same name a program declares, nor another type.
    [Fact]
    public void ASpanIsCoreLibsOfAnyElement()
    {
        static CliTypeIdentity Of(AssemblyIdentity assembly, string name) => CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(assembly, "System", name, true), [CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false)]);

        Assert.True(SpanTypes.IsSpan(Of(Core, "ReadOnlySpan`1")));
        Assert.True(SpanTypes.IsSpan(Of(Core, "Span`1")));
        Assert.True(SpanTypes.IsSpan(Span));
        Assert.False(SpanTypes.IsSpan(Of(new("Program"), "Span`1")));
        Assert.False(SpanTypes.IsSpan(Of(Core, "Memory`1")));
        Assert.False(SpanTypes.IsSpan(Other));
    }

    [Fact]
    public void TheAddressReadDeciderNeedsBothReaders()
    {
        Assert.Throws<ArgumentNullException>(() => new ParameterAddressReadDecider(null!, new ParameterFieldLoadReader()));
        Assert.Throws<ArgumentNullException>(() => new ParameterAddressReadDecider(new SpanPropertyReadReader(new Calls()), null!));
    }

    private static MethodInstanceModel Method(string name, CliTypeIdentity declaringType)
    {
        var signature = new MethodSignatureModel(Char, []);
        var definition = new MethodDefinitionModel(new(Core, 0x06000002), new(Core, 0x02000002), name, false, signature, 1);
        return new(definition, declaringType, [], signature);
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }

    private static CilOperand.FieldInstance Field(string name, CliTypeIdentity? span = null)
    {
        var definition = new FieldDefinitionModel(new(Core, name == "_length" ? 0x04000002 : 0x04000001), new(Core, 0x02000001), name,
            CliValueKind.I4, false);
        return new(new FieldInstanceModel(definition, span ?? Span, CliTypeIdentity.Primitive("i4", CliValueKind.I4)));
    }

    private static CilInstruction Instruction(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());
}
