// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.StructStubs;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.StructStubs;

public sealed class AssemblyStructSourceTests
{
    private const string Source = """
        using System.Runtime.InteropServices;
        public struct Flags { public bool A; public int B; }
        public struct Plain { public int A; }
        public class Class { public static int Shared; }
        public struct Mixed { public static int Shared; public int Own; }
        public delegate void Handler();
        public static unsafe class Native
        {
            [DllImport("lib")] public static extern int Import(Flags a);
            [DllImport("lib")] public static extern int Both(Flags a, bool b);
            [DllImport("lib")] public static extern int Blittable(Plain a);
            [DllImport("lib")] public static extern int Foreign(System.DateTime a);
            [DllImport("lib")] public static extern int Calling(Handler a);
            [DllImport("lib")] public static extern int Classes(Class a);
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

    [Fact]
    public void AnAssemblysOwnStructsAreDescribedAndAnotherIsMissed()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var source = new AssemblyStructSourceFactory().Create(assembly.Definitions());
        CliTypeIdentity Parameter(string method) => assembly.Signature(assembly.Method(method)).ParameterSignatureTypes[0];

        var flags = source.Describe(Parameter("Import"));

        Assert.Equal("Flags", flags!.Value.Definition.Name);
        Assert.Equal(["A", "B"], flags.Value.Fields.Select(field => field.Name));
        Assert.True(source.Describe(Parameter("Calling"))!.Value.Definition.IsDelegate);
        Assert.False(source.Missed);
        Assert.Null(source.Describe(Parameter("Foreign")));
        Assert.True(source.Missed);
        Assert.Null(source.Describe(Parameter("Classes")));
        Assert.Throws<ArgumentNullException>("type", () => source.Describe(null!));
    }

    [Fact]
    public void AStaticFieldIsNoPartOfAStruct()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var definitions = assembly.Definitions();
        var mixed = definitions.Signatures.GetTypeFromDefinition(definitions.Reader, assembly.Type("Mixed"), 0x11);

        Assert.Equal(["Own"], new AssemblyStructSource(definitions).Describe(mixed)!.Value.Fields.Select(field => field.Name));
    }
}
