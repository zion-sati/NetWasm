// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;

namespace NetWasm.Compiler.Metadata.Tests.NativeStubs;

public sealed class NativeVariadicSignatureLowererTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Pointer = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
    private static readonly MethodSignatureModel Managed = new(Int32, [Int32, Int32, Int32]);

    // A signature that needs no stub keeps its own types; one that does takes its stub's.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheParametersAfterTheFixedOnesBecomeTheBuffersAddress(bool lowered)
    {
        var stubs = new Stubs(lowered ? new(Pointer, [Pointer, Int32, Int32]) : null);

        var native = new NativeVariadicSignatureLowerer(stubs).Lower(Managed, new(1));

        Assert.Equal(lowered ? Pointer : Int32, native.ReturnSignatureType);
        Assert.Equal([lowered ? Pointer : Int32, Pointer], native.ParameterSignatureTypes);
        Assert.Same(Managed, stubs.Asked);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var lowerer = new NativeVariadicSignatureLowerer(new Stubs(null));

        Assert.Throws<ArgumentNullException>("stubs", () => new NativeVariadicSignatureLowerer(null!));
        Assert.Throws<ArgumentNullException>("signature", () => lowerer.Lower(null!, new(0)));
        Assert.Throws<ArgumentNullException>("call", () => lowerer.Lower(Managed, null!));
    }

    private sealed class Stubs(MethodSignatureModel? native) : INativeMarshallingStubPlanner
    {
        public MethodSignatureModel? Asked { get; private set; }

        public MethodSignatureModel? Plan(MethodSignatureModel signature, NativeImportDeclaration? import, INativeStructLayoutPlanner? structs)
        {
            Asked = signature;
            return native;
        }
    }
}
