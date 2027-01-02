// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;

namespace NetWasm.Compiler.Metadata.Tests.NativeStubs;

public sealed class NativeMarshallingStubPlannerTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");

    // A custom modifier (modreq or modopt) leaves the position's marshalling as its type's: a modified class converts
    // to a native-sized integer, a modified int32 passes unchanged.
    [Fact]
    public void AModifiedPositionMarshalsAsItsType()
    {
        var modifier = CliTypeIdentity.Named(CoreLib, "System.Runtime.CompilerServices", "IsVolatile", false);
        var text = CliTypeIdentity.Named(CoreLib, "System", "String", false);
        var int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);

        var lowered = new NativeMarshallingStubPlanner().Plan(new MethodSignatureModel(int32,
            [CliTypeIdentity.Modified(text, modifier, isRequired: true), CliTypeIdentity.Modified(int32, modifier, isRequired: false)]), import: null, structs: null);

        Assert.NotNull(lowered);
        Assert.Equal(CliValueKind.NativeInt, lowered.ParameterSignatureTypes[0].StackKind);
        Assert.Equal(CliTypeShape.Modified, lowered.ParameterSignatureTypes[1].Shape);
    }

    // Where the import keeps runtime marshalling, a modified bool or char is the scalar its type marshals as, by value
    // and by reference.
    [Fact]
    public void AModifiedBoolMarshalsAsItsNativeScalar()
    {
        var modifier = CliTypeIdentity.Named(CoreLib, "System.Runtime.CompilerServices", "IsConst", false);
        var flag = CliTypeIdentity.Modified(CliTypeIdentity.Primitive("bool", CliValueKind.I4), modifier, isRequired: false);
        var import = new NativeImportDeclaration("mule", "f", default, IsVarArg: false, HasMarshalling: false, null);

        var lowered = new NativeMarshallingStubPlanner().Plan(new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void),
            [flag, CliTypeIdentity.ManagedByReference(flag)]), import, structs: null)!;

        Assert.Equal(["primitive:i4", "primitive:i4&"], lowered.ParameterSignatureTypes.Select(type => type.CanonicalName));
    }

    // A [MarshalAs] a bool cannot take keeps the position's type and still makes a stub, whose builder reports it.
    [Fact]
    public void AMarshalAsABoolCannotTakeKeepsItsType()
    {
        var flag = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
        var import = new NativeImportDeclaration("mule", "f", default, IsVarArg: false, HasMarshalling: false, null)
        {
            MarshalAs = NativeMarshalAsTypes.None with { Parameters = [UnmanagedType.LPStr] },
        };

        var lowered = new NativeMarshallingStubPlanner().Plan(
            new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [flag]), import, structs: null)!;

        Assert.Equal([flag], lowered.ParameterSignatureTypes);
    }

    // SetLastError makes a stub of a signature nothing else changes; without it such an import stays as declared.
    [Theory]
    [InlineData(MethodImportAttributes.SetLastError, true)]
    [InlineData(MethodImportAttributes.CallingConventionCDecl, false)]
    public void SetLastErrorAloneMakesAStub(MethodImportAttributes attributes, bool stub)
    {
        var int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var import = new NativeImportDeclaration("mule", "f", attributes, IsVarArg: false, HasMarshalling: false, null);

        var lowered = new NativeMarshallingStubPlanner().Plan(new MethodSignatureModel(int32, [int32]), import, structs: null);

        CliTypeIdentity[] expected = stub ? [int32, int32] : [];
        CliTypeIdentity[] actual = lowered is null ? [] : [lowered.ReturnSignatureType, .. lowered.ParameterSignatureTypes];
        Assert.Equal(expected, actual);
    }

    // A class or an array, by value or by reference, passes as a native-sized integer.
    [Fact]
    public void AClassAndAnArrayPassAsNativeIntegers()
    {
        var text = CliTypeIdentity.Named(CoreLib, "System", "String", false);
        var numbers = CliTypeIdentity.SzArray(Int32);

        var lowered = new NativeMarshallingStubPlanner().Plan(
            new(Int32, [text, CliTypeIdentity.ManagedByReference(text), numbers]), import: null, structs: null)!;

        Assert.Equal([NativeInt, CliTypeIdentity.ManagedByReference(NativeInt), NativeInt], lowered.ParameterSignatureTypes);
    }

    // A [MarshalAs] that contradicts a number's type makes a stub, whose builder reports it; one that restates it none.
    [Theory]
    [InlineData(UnmanagedType.LPStr, true)]
    [InlineData(UnmanagedType.I4, false)]
    public void AMarshalAsThatContradictsANumberMakesAStub(UnmanagedType marshalAs, bool stub)
    {
        var import = new NativeImportDeclaration("mule", "f", default, IsVarArg: false, HasMarshalling: false, null)
        {
            MarshalAs = NativeMarshalAsTypes.None with { Parameters = [marshalAs] },
        };

        var lowered = new NativeMarshallingStubPlanner().Plan(new(Int32, [Int32]), import, structs: null);

        Assert.Equal(stub, lowered is not null);
    }

    // A struct whose native copy differs passes as the Wasm C ABI passes that copy: as its one scalar, or by address; by
    // reference always by address; and as a result through a leading pointer when it is no scalar.
    [Fact]
    public void AStructThatConvertsPassesAsItsNativeCopy()
    {
        var single = Struct("Single");
        var pair = Struct("Pair");
        var structs = new Layouts(new() { [single] = Converting(Int32), [pair] = Converting(null) });
        var planner = new NativeMarshallingStubPlanner();

        var byScalar = planner.Plan(new(single, [single, CliTypeIdentity.ManagedByReference(single), pair]), import: null, structs)!;
        var byAddress = planner.Plan(new(pair, [Int32]), import: null, structs)!;

        Assert.Equal([Int32, Int32, NativeInt, NativeInt], [byScalar.ReturnSignatureType, .. byScalar.ParameterSignatureTypes]);
        Assert.Equal([CliTypeIdentity.FromStackKind(CliValueKind.Void), NativeInt, Int32],
            [byAddress.ReturnSignatureType, .. byAddress.ParameterSignatureTypes]);
    }

    // A struct with no layout, or whose native copy is the struct itself, passes as declared.
    [Fact]
    public void AStructThatDoesNotConvertMakesNoStub()
    {
        var plain = Struct("Plain");
        var unknown = Struct("Unknown");
        var structs = new Layouts(new() { [plain] = Converting(Int32) with { Converts = false } });

        Assert.Null(new NativeMarshallingStubPlanner().Plan(new(plain, [plain, unknown]), import: null, structs));
    }

    [Fact]
    public void ItsSignatureIsRequired() =>
        Assert.Throws<ArgumentNullException>("signature", () => new NativeMarshallingStubPlanner().Plan(null!, null, null));

    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);

    private static CliTypeIdentity Struct(string name) => CliTypeIdentity.Named(new("Fixture"), "Fixture", name, true);

    private static NativeStructLayout Converting(CliTypeIdentity? scalar) => new(4, 4, [], Converts: true) { Scalar = scalar };

    private sealed class Layouts(Dictionary<CliTypeIdentity, NativeStructLayout> layouts) : INativeStructLayoutPlanner
    {
        public NativeStructLayout? Plan(CliTypeIdentity type, int pointerSize) => layouts.GetValueOrDefault(type);
    }
}
