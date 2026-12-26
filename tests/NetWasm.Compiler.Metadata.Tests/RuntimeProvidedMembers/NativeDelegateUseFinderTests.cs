// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class NativeDelegateUseFinderTests
{
    // Only a reference to Marshal's method makes such a delegate, whichever overload; a program's own method of that name, or
    // another of Marshal's, does not.
    [Theory]
    [InlineData("_ = Marshal.GetDelegateForFunctionPointer<Action>(0);", true)]
    [InlineData("_ = Marshal.GetDelegateForFunctionPointer(0, typeof(Action));", true)]
    [InlineData("_ = Marshal.SizeOf<int>(); GetDelegateForFunctionPointer<int>(); new Holder<int>().GetDelegateForFunctionPointer();", false)]
    [InlineData("", false)]
    public void FindsAProgramThatConvertsAPointer(string statement, bool finds)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("NativeDelegates", $$"""
            using System;
            using System.Runtime.InteropServices;
            public sealed class Holder<T> { public void GetDelegateForFunctionPointer() { } }
            public static class Program
            {
                public static void Run()
                {
                    {{statement}}
                }

                public static void GetDelegateForFunctionPointer<T>() { }
            }
            """);
        using var lease = MetadataCompilationTestFactory.Load(library, [assets.CoreLib]);

        Assert.Equal(finds, Finder(lease.Snapshot).Finds(lease.Snapshot, "GetDelegateForFunctionPointer"));
    }

    // It looks for the one conversion it is asked for.
    [Theory]
    [InlineData("GetFunctionPointerForDelegate", true)]
    [InlineData("GetDelegateForFunctionPointer", false)]
    public void FindsTheConversionItIsAskedFor(string conversion, bool finds)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("NativePointers", """
            using System;
            using System.Runtime.InteropServices;
            public static class Program { public static nint Run(Action action) => Marshal.GetFunctionPointerForDelegate(action); }
            """);
        using var lease = MetadataCompilationTestFactory.Load(library, [assets.CoreLib]);

        Assert.Equal(finds, Finder(lease.Snapshot).Finds(lease.Snapshot, conversion));
    }

    // A P/Invoke converts the delegates in its own signature, and a delegate type those in its own once either conversion is made.
    [Theory]
    [InlineData("[DllImport(\"c\")] public static extern void F(Plain a);", true, false)]
    [InlineData("[DllImport(\"c\")] public static extern Plain F();", false, true)]
    [InlineData("[DllImport(\"c\")] public static extern void F(ref Plain a);", true, true)]
    [InlineData("[DllImport(\"c\")] public static extern void F(Nested a);", true, false)]
    [InlineData("[DllImport(\"c\")] public static extern void F(Plain[] a);", true, true)]
    [InlineData("[DllImport(\"c\")] public static extern void F(Nested a); public delegate int Nesting(Plain a);", true, true)]
    [InlineData("public static unsafe void F(delegate* unmanaged<Plain, void> f, Plain a) => f(a);", true, false)]
    [InlineData("[DllImport(\"c\")] public static extern void F(string a); public delegate int Nesting(Plain a);", false, false)]
    [InlineData("public delegate int Nesting(Plain a);", false, false)]
    public void FindsTheDelegatesOfNativeSignatures(string member, bool pointers, bool delegates)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileUnsafeSource("NativeSignatures", $$"""
            using System.Runtime.InteropServices;
            public delegate int Plain(int a); public delegate int Nested(int a);
            public static class Program { {{member}} }
            """);
        using var lease = MetadataCompilationTestFactory.Load(library, [assets.CoreLib]);
        var finder = Finder(lease.Snapshot);

        Assert.Equal((pointers, delegates), (finder.Finds(lease.Snapshot, "GetFunctionPointerForDelegate"),
            finder.Finds(lease.Snapshot, "GetDelegateForFunctionPointer")));
    }

    private static NativeDelegateUseFinder Finder(MetadataCompilationSnapshot snapshot) =>
        new(new Delegates(snapshot), new Fields(false));

    // Writing a structure makes pointers and reading one makes delegates, in a program whose structures hold a delegate.
    [Theory]
    [InlineData("Marshal.StructureToPtr(1, 0, false);", true, true, false)]
    [InlineData("_ = Marshal.PtrToStructure<int>(0);", true, false, true)]
    [InlineData("Marshal.StructureToPtr(1, 0, false);", false, false, false)]
    [InlineData("_ = Marshal.PtrToStructure<int>(0);", false, false, false)]
    [InlineData("_ = Marshal.SizeOf<int>();", true, false, false)]
    public void MarshalsStructureMembersConvertDelegateFields(string statement, bool hasFields, bool pointers, bool delegates)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("NativeFields", $$"""
            using System.Runtime.InteropServices;
            public static class Program { public static void Run() { {{statement}} } }
            """);
        using var lease = MetadataCompilationTestFactory.Load(library, [assets.CoreLib]);
        var finder = new NativeDelegateUseFinder(new Delegates(lease.Snapshot), new Fields(hasFields));

        Assert.Equal((pointers, delegates), (finder.Finds(lease.Snapshot, "GetFunctionPointerForDelegate"),
            finder.Finds(lease.Snapshot, "GetDelegateForFunctionPointer")));
    }

    private sealed class Fields(bool finds) : INativeDelegateFieldFinder
    {
        public bool Finds(MetadataCompilationSnapshot snapshot) => finds;
    }

    // The delegate types of a compiled program, by the stubs their assemblies got.
    private sealed class Delegates(MetadataCompilationSnapshot snapshot) : INativeDelegateHolderFinder
    {
        public bool Finds(CliTypeIdentity type) => snapshot.Types.Any(candidate => candidate.IsDelegate &&
            CliTypeIdentity.FromDefinition(candidate).Equals(type.Shape == CliTypeShape.SzArray ? type.ElementType! : type));
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("snapshot", () => new NativeDelegateUseFinder(new NamedDelegateTypes(), new Fields(false)).Finds(null!, "x"));
        Assert.Throws<ArgumentNullException>("delegates", () => new NativeDelegateUseFinder(null!, new Fields(false)));
        Assert.Throws<ArgumentNullException>("fields", () => new NativeDelegateUseFinder(new NamedDelegateTypes(), null!));
        Assert.Throws<ArgumentNullException>("conversion", () => new NativeDelegateUseFinder(new NamedDelegateTypes(), new Fields(false)).Finds(new([], new("CoreLib"), [], [], []), null!));
    }
}
