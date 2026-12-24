// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies;
using NetWasm.Compiler.Metadata.Assemblies.Methods;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeImports;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Methods;

public sealed class NativeImportMethodBuilderTests
{
    private static readonly NativeMarshallingStubPlanner Stubs = new();

    private const string Source = """
        using System.Runtime.InteropServices;
        public struct Pair { public int A, B; }
        public static class Native
        {
            [DllImport("lib")] public static extern int Flag(bool a);
            [DllImport("lib")] public static extern int Raw(int a);
            [DllImport("lib")] public static extern int Struct(Pair a);
            [DllImport("lib")] public static extern int Handle(HandleRef a);
            public static int Managed(bool a) => 0;
        }
        """;

    [Fact]
    public void AMarshalledImportIsAStubOverItsNativeMethod()
    {
        using var assembly = CompiledAssembly.Of(Source);

        var built = Build(assembly, "Flag");

        var native = Assert.Single(built.Added);
        Assert.Equal((true, new NativeMarshallingStub(native.Key), null), (built.Binds, built.Stub, built.Forwarder));
        Assert.Equal((NativeMarshallingStubSignature.NativeMethodToken(assembly.Key(assembly.Method("Flag")).MetadataToken), "Flag", true, true),
            (native.Key.MetadataToken, native.Name, native.IsStatic, native.IsStackTraceHidden));
        Assert.Equal(assembly.Tables().NativeImports[assembly.Key(assembly.Method("Flag")).MetadataToken], native.NativeImport);
        var lowered = Stubs.Plan(assembly.Signature(assembly.Method("Flag")), native.NativeImport, null)!;
        Assert.Equal(lowered.ReturnSignatureType, native.Signature.ReturnSignatureType);
        Assert.Equal(lowered.ParameterSignatureTypes, native.Signature.ParameterSignatureTypes);
    }

    [Fact]
    public void AnImportOfAStructIsForwarded()
    {
        using var assembly = CompiledAssembly.Of(Source);

        var built = Build(assembly, "Struct");

        var forwarder = Assert.Single(built.Added);
        Assert.Equal((true, null, forwarder.Key), (built.Binds, built.Stub, built.Forwarder));
        Assert.Equal((NativeImportForwarders.Token(assembly.Key(assembly.Method("Struct")).MetadataToken), assembly.Key(assembly.Method("Struct")), true),
            (forwarder.Key.MetadataToken, forwarder.ForwardsNativeImport!.Value, forwarder.IsStackTraceHidden));
    }

    [Fact]
    public void AnyOtherMethodHasNothingBesideIt()
    {
        using var assembly = CompiledAssembly.Of(Source);

        Assert.Same(NativeImportMethods.None, Build(assembly, "Raw"));
        Assert.Same(NativeImportMethods.None, Build(assembly, "Managed"));
        Assert.Equal((false, 0), (Build(assembly, "Flag", binds: false).Binds, Build(assembly, "Flag", binds: false).Added.Length));
    }

    // What a stub cannot express stays an import.
    [Fact]
    public void AnInexpressibleImportHasNoStub()
    {
        using var assembly = CompiledAssembly.Of(Source);

        Assert.Null(Build(assembly, "Flag", import => import with { IsVarArg = true }).Stub);
        Assert.Null(Build(assembly, "Flag", import => import with { TranslatesHResult = true }).Stub);
        Assert.Null(Build(assembly, "Flag", import => import with { HasMarshalling = true }).Stub);
        Assert.Null(Build(assembly, "Flag", isGeneric: true).Stub);
        Assert.Null(Build(assembly, "Flag", disablesRuntimeMarshalling: true).Stub);
    }

    // A variadic call takes the buffer its stub writes, under disabled runtime marshalling only when it is blittable.
    [Fact]
    public void AVariadicCallIsAStub()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var variadic = new NativeVariadicCall(0);

        Assert.Equal(variadic, Build(assembly, "Flag", variadic: variadic).Stub!.Variadic);
        Assert.Equal(variadic, Build(assembly, "Raw", variadic: variadic, disablesRuntimeMarshalling: true).Stub!.Variadic);
        Assert.Null(Build(assembly, "Handle", variadic: variadic, disablesRuntimeMarshalling: true).Stub);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var builder = new NativeImportMethodBuilder(NativeLibraryBinding.All, Stubs, new NativeVariadicSignatureLowerer(Stubs));
        var key = assembly.Key(assembly.Method("Raw"));

        Assert.Throws<ArgumentNullException>("tables", () => builder.Build(null!, key, false, key, "Raw", assembly.Signature(assembly.Method("Raw"))));
        Assert.Throws<ArgumentNullException>("signature", () => builder.Build(assembly.Tables(), key, false, key, "Raw", null!));
    }

    private static NativeImportMethods Build(CompiledAssembly assembly, string name, Func<NativeImportDeclaration, NativeImportDeclaration>? change = null,
        bool isGeneric = false, bool binds = true, bool disablesRuntimeMarshalling = false, NativeVariadicCall? variadic = null)
    {
        var tables = assembly.Tables();
        var key = assembly.Key(assembly.Method(name));
        tables = tables with
        {
            DisablesRuntimeMarshalling = disablesRuntimeMarshalling,
            NativeImports = tables.NativeImports.ToDictionary(pair => pair.Key, pair => change is null ? pair.Value : change(pair.Value)),
            VariadicCalls = variadic is null ? new Dictionary<int, NativeVariadicCall>() : new Dictionary<int, NativeVariadicCall> { [key.MetadataToken] = variadic },
        };
        return new NativeImportMethodBuilder(new Binds(binds), Stubs, new NativeVariadicSignatureLowerer(Stubs)).Build(tables, new(assembly.Identity, 0x02000003), isGeneric, key, name,
            assembly.Signature(assembly.Method(name)));
    }

    private sealed class Binds(bool binds) : INativeImportBinder
    {
        bool INativeImportBinder.Binds(NativeImportDeclaration declaration) => binds;
    }
}
