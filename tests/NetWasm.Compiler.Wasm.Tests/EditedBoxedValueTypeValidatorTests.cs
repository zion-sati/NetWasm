// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Tests.RectangularAddresses;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class EditedBoxedValueTypeValidatorTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly RuntimeImportSelection Runtime = new(WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false, IncludeTypeExtension: true);

    // The object's type is compared with the one that the code names. The runtime is asked about any other, with the table that has both.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheRuntimeIsAskedAboutAnotherType(WasmTarget target)
    {
        var (listing, imports, writer) = (new Listing(), new FakeImports(17), new RecordingInstructionWriter());

        Validator(listing, isNumber: true, imports, target).Validate(writer, 3, Int32, OptionalFunctionIndex.At(7), Runtime);

        var code = writer.ToInstructions();
        Assert.Empty(listing.Asked);
        Assert.Equal([RuntimeImportSymbol.TypeSharesNumber], imports.Symbols);
        Assert.Equal(
            [
                WasmOpcodes.LocalGet, WasmOpcodes.I32Load, WasmOpcodes.I32Constant, WasmOpcodes.I32NotEqual, WasmOpcodes.If,
                target == WasmTarget.Wasm64 ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant, WasmOpcodes.LocalGet, WasmOpcodes.I32Load, WasmOpcodes.I32Constant,
                WasmOpcodes.Call, WasmOpcodes.I32EqualZero, WasmOpcodes.If,
            ], code.Take(12).Select(static instruction => instruction.Opcode));
        Assert.Equal((3u, 21, 3u, 21, 17u),
            (code[0].Operand.UnsignedValue, code[2].Operand.SignedValue, code[6].Operand.UnsignedValue, code[8].Operand.SignedValue, code[9].Operand.UnsignedValue));
        Assert.True(ContainsManagedThrow(code));
        Assert.Equal([WasmOpcodes.End, WasmOpcodes.End], code.TakeLast(2).Select(static instruction => instruction.Opcode));
    }

    // The runtime could not tell a native integer from any other object.
    [Fact]
    public void ATypeThatIsNoSuchNumberKeepsItsList()
    {
        var (listing, imports, writer) = (new Listing(), new FakeImports(17), new RecordingInstructionWriter());

        Validator(listing, isNumber: false, imports, WasmTarget.Wasm32).Validate(writer, 3, Int32, OptionalFunctionIndex.At(7), Runtime, ManagedExceptionKind.NullReference);

        Assert.Equal([(3, Int32, OptionalFunctionIndex.At(7), Runtime, ManagedExceptionKind.NullReference)], listing.Asked);
        Assert.Empty(imports.Symbols);
        Assert.Empty(writer.ToInstructions());
    }

    [Fact]
    public void EachDependencyHasToBeGiven()
    {
        var layouts = new RecordingLayoutProvider();
        var (listing, numbers, types, table, imports) = (new Listing(), new Numbers(true), new Layouts(), new Table(), new FakeImports(17));
        var (addresses, exceptions) = (new AddressInstructionEmitter(layouts), new ImplicitExceptionEmitter(layouts));

        Assert.Throws<ArgumentNullException>("listing", () => new EditedBoxedValueTypeValidator(null!, numbers, types, table, addresses, imports, exceptions));
        Assert.Throws<ArgumentNullException>("numbers", () => new EditedBoxedValueTypeValidator(listing, null!, types, table, addresses, imports, exceptions));
        Assert.Throws<ArgumentNullException>("typeLayouts", () => new EditedBoxedValueTypeValidator(listing, numbers, null!, table, addresses, imports, exceptions));
        Assert.Throws<ArgumentNullException>("staticData", () => new EditedBoxedValueTypeValidator(listing, numbers, types, null!, addresses, imports, exceptions));
        Assert.Throws<ArgumentNullException>("addresses", () => new EditedBoxedValueTypeValidator(listing, numbers, types, table, null!, imports, exceptions));
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new EditedBoxedValueTypeValidator(listing, numbers, types, table, addresses, null!, exceptions));
        Assert.Throws<ArgumentNullException>("exceptions", () => new EditedBoxedValueTypeValidator(listing, numbers, types, table, addresses, imports, null!));
        Assert.Throws<ArgumentNullException>("code", () => Validator(listing, isNumber: true, imports, WasmTarget.Wasm32).Validate(null!, 3, Int32, OptionalFunctionIndex.At(7), Runtime));
    }

    private static EditedBoxedValueTypeValidator Validator(Listing listing, bool isNumber, FakeImports imports, WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        return new(listing, new Numbers(isNumber), new Layouts(), new Table(), new AddressInstructionEmitter(layouts), imports, new ImplicitExceptionEmitter(layouts));
    }

    private sealed class Listing : IBoxedValueTypeValidator
    {
        public List<(int, CliTypeIdentity, OptionalFunctionIndex, RuntimeImportSelection, ManagedExceptionKind)> Asked { get; } = [];

        public void Validate(IWasmInstructionWriter code, int objectLocal, CliTypeIdentity targetType, OptionalFunctionIndex throwFunction, RuntimeImportSelection runtime,
            ManagedExceptionKind mismatchException = ManagedExceptionKind.InvalidCast) => Asked.Add((objectLocal, targetType, throwFunction, runtime, mismatchException));
    }

    private sealed class Numbers(bool isNumber) : IEnumNumberClassifier
    {
        public bool IsEnumNumber(CliTypeIdentity type) => isNumber;
    }

    private sealed class Layouts : ITypeLayoutProvider
    {
        public ProgramNumber StringTypeId => throw new NotSupportedException();
        public ProgramNumber TypeTypeId => throw new NotSupportedException();
        public ObjectLayout GetObjectLayout(EntityKey type) => throw new NotSupportedException();
        public ObjectLayout GetObjectLayout(CliTypeIdentity type) => new(21, 16, []);

        public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout) => throw new NotSupportedException();
    }

    private sealed class Table : IStaticDataLayout
    {
        public StringLayout GetStringLayout(string value) => throw new NotSupportedException();
        public int StaticDataEnd => throw new NotSupportedException();
        public int StaticRootTableAddress => throw new NotSupportedException();
        public ImmutableArray<DataSegment> DataSegments => throw new NotSupportedException();
        public ProgramNumber TypeTableAddress => new(ProgramNumberKind.TypeTable, 160);
    }
}
