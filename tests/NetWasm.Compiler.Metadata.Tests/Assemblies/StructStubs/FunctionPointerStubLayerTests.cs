// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;
using NetWasm.Compiler.Metadata.Assemblies;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.StructStubs;

public sealed class FunctionPointerStubLayerTests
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
                delegate* unmanaged<int, int> blittable, delegate* unmanaged<System.DateTime, bool, int> foreign, delegate* unmanaged[Fastcall, SuppressGCTransition]<bool, void> odd)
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

    private static readonly FunctionPointerStubLayer Layer = new(new NativeStructLayoutPlannerFactory(), new NativeMarshallingStubPlanner());

    // One stub for each unmanaged signature that takes marshalling: a struct with a bool, a bool, a bool behind
    // conventions and modifiers. Locals, managed, blittable, open and unsupported signatures have none.
    [Fact]
    public void AMarshalledSignatureBecomesAStub()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var definitions = assembly.Definitions();
        var structs = new AssemblyStructSource(definitions);
        var before = definitions.Methods.Keys.ToHashSet();

        for (var row = 1; row <= definitions.Reader.GetTableRowCount(TableIndex.StandAloneSig); row++) Layer.Lay(definitions, row, structs);

        var stubs = definitions.Methods.Where(pair => !before.Contains(pair.Key)).Select(pair => pair.Value).ToArray();
        Assert.All(stubs, stub =>
        {
            Assert.StartsWith("<calli>", stub.Name, StringComparison.Ordinal);
            Assert.True(stub.IsStatic && stub.IsStackTraceHidden);
            Assert.Equal(stub.Key, stub.NativeMarshallingStub!.NativeMethod);
            Assert.NotNull(stub.NativeMarshallingStub.FunctionPointer);
            Assert.Equal(CliValueKind.NativeInt, stub.Signature.ParameterTypes[^1]);
            Assert.NotEqual(CliTypeShape.Modified, stub.Signature.ReturnSignatureType.Shape);
        });
        var types = stubs.Select(stub => string.Join(",", stub.Signature.ParameterSignatureTypes.SkipLast(1).Select(type => type.FullName ?? type.CanonicalName)) +
            "->" + stub.Signature.ReturnSignatureType.StackKind).ToArray();
        // The struct of another assembly is passed as it is until the compilation lays it out; the bool beside it converts already.
        Assert.Equal(["Flags->I4", "System.DateTime,primitive:bool->I4", "primitive:bool->I4", "primitive:bool->I4", "primitive:bool->ManagedAddress"],
            types.Order(StringComparer.Ordinal));
        Assert.True(structs.Missed);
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
