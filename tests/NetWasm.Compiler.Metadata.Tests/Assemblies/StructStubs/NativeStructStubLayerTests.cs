// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;
using NetWasm.Compiler.Metadata.Assemblies;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.StructStubs;

public sealed class NativeStructStubLayerTests
{
    private const string Source = """
        using System.Runtime.InteropServices;
        public struct Flags { public bool A; public int B; }
        public struct Plain { public int A; }
        public class Class { public static int Shared; }
        public struct Mixed { public static int Shared; public int Own; }
        public static unsafe class Native
        {
            [DllImport("lib")] public static extern int Import(Flags a);
            [DllImport("lib")] public static extern int Both(Flags a, bool b);
            [DllImport("lib")] public static extern int Blittable(Plain a);
            [DllImport("lib")] public static extern int Foreign(System.DateTime a);
            public static int Managed(Flags a) => 0;
            public static int Calls(delegate* unmanaged<Flags, int> a, delegate* unmanaged[Cdecl]<bool, int> b, delegate*<bool, int> managed,
                delegate* unmanaged<int, int> blittable, delegate* unmanaged<System.DateTime, bool, int> foreign, delegate* unmanaged[Thiscall]<bool, void> odd)
            {
                var local = 1; Use(ref local);
                odd(true);
                return a(default) + b(true) + managed(true) + blittable(1) + foreign(default, true);
            }
            public static T Result<T>(delegate* unmanaged<T, bool, T> a, T value) => a(value, true);
            public static ref readonly int Reference(delegate* unmanaged<bool, ref readonly int> a) => ref a(true);
            public static int Suppressed(delegate* unmanaged[SuppressGCTransition]<bool, int> a) => a(true);
            private static void Use(ref int a) { }
        }
        """;

    private static readonly NativeStructStubLayer Layer = new(new NativeStructLayoutPlannerFactory(), new NativeMarshallingStubPlanner());

    [Fact]
    public void AnImportOfAMarshalledStructBecomesAStub()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var definitions = assembly.Definitions();
        var token = assembly.Key(assembly.Method("Import")).MetadataToken;
        var import = definitions.Methods[token].NativeImport;

        Layer.Lay(definitions, token, new AssemblyStructSource(definitions));

        var method = definitions.Methods[token];
        var native = definitions.Methods[NativeMarshallingStubSignature.NativeMethodToken(token)];
        Assert.Equal((null, native.Key), (method.NativeImport, method.NativeMarshallingStub!.NativeMethod));
        Assert.Equal((import, "Import", true, true), (native.NativeImport, native.Name, native.IsStatic, native.IsStackTraceHidden));
        Assert.NotEqual(method.Signature, native.Signature);
        // The native method is in its native form already.
        var count = definitions.Methods.Count;
        Layer.Lay(definitions, native.Key.MetadataToken, new AssemblyStructSource(definitions));
        Assert.Equal((count, native), (definitions.Methods.Count, definitions.Methods[native.Key.MetadataToken]));
    }

    [Fact]
    public void AStubsNativeMethodTakesTheStructsNativeForm()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var definitions = assembly.Definitions();
        var token = assembly.Key(assembly.Method("Both")).MetadataToken;
        var stub = definitions.Methods[token].NativeMarshallingStub!;
        var before = definitions.Methods[stub.NativeMethod.MetadataToken];

        Layer.Lay(definitions, token, new AssemblyStructSource(definitions));

        Assert.Same(stub, definitions.Methods[token].NativeMarshallingStub);
        Assert.NotEqual(before.Signature, definitions.Methods[stub.NativeMethod.MetadataToken].Signature);
    }

    [Theory]
    [InlineData("Blittable")]
    [InlineData("Managed")]
    [InlineData("Foreign")]
    [InlineData("Import", true)]
    [InlineData("Import", false, true)]
    [InlineData("Import", false, false, true)]
    [InlineData("Both", false, false, false, true)]
    public void AnyOtherMethodIsLeftAlone(string name, bool varArg = false, bool translates = false, bool marshals = false, bool variadic = false)
    {
        using var assembly = CompiledAssembly.Of(Source);
        var definitions = assembly.Definitions();
        var token = assembly.Key(assembly.Method(name)).MetadataToken;
        var method = definitions.Methods[token];
        definitions.Methods[token] = method = method with
        {
            NativeImport = method.NativeImport is { } import
                ? import with { IsVarArg = varArg, TranslatesHResult = translates, HasMarshalling = marshals }
                : null,
            NativeMarshallingStub = variadic ? method.NativeMarshallingStub! with { Variadic = new(1) } : method.NativeMarshallingStub,
        };
        var before = definitions.Methods.ToArray();

        Layer.Lay(definitions, token, new AssemblyStructSource(definitions));

        Assert.Equal(before, definitions.Methods.ToArray());
    }

    // C# declares no generic P/Invoke, but metadata may.
    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void AGenericImportIsLeftAlone(int methodArity, int typeArity)
    {
        using var assembly = CompiledAssembly.Of(Source);
        var definitions = assembly.Definitions();
        var token = assembly.Key(assembly.Method("Import")).MetadataToken;
        var method = definitions.Methods[token] = definitions.Methods[token] with { GenericArity = methodArity };
        var owner = method.DeclaringType.MetadataToken;
        definitions.Types[owner] = definitions.Types[owner] with { GenericArity = typeArity };

        Layer.Lay(definitions, token, new AssemblyStructSource(definitions));

        Assert.Same(method, definitions.Methods[token]);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var definitions = assembly.Definitions();

        Assert.Throws<ArgumentNullException>("definitions", () => Layer.Lay(null!, 1, new AssemblyStructSource(definitions)));
        Assert.Throws<ArgumentNullException>("structs", () => Layer.Lay(definitions, 1, null!));
    }
}
