// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.NativeStubs;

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

    [Fact]
    public void ItsSignatureIsRequired() =>
        Assert.Throws<ArgumentNullException>("signature", () => new NativeMarshallingStubPlanner().Plan(null!, null, null));
}
