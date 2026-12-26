// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.Compiler.Metadata.TypeReach;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests.TypeReach;

public sealed class NamedTypeReaderTests
{
    // Each statement's operand, and every type it names besides the core library's.
    [Theory]
    [InlineData("System.GC.KeepAlive(typeof(Named));", "Space.Named")]
    [InlineData("System.GC.KeepAlive(typeof(Named.Inside));", "Space.Named+Inside")]
    [InlineData("Named.Method();", "Space.Named")]
    [InlineData("Named.Field = 1;", "Space.Named")]
    [InlineData("Global.Method();", "Global")]
    [InlineData("System.GC.KeepAlive(typeof(Pair<Named, Other[]>));", "Space.Named Space.Other Space.Pair`2")]
    [InlineData("_ = new Pair<Other[,], System.Action<Named>>();", "Space.Named Space.Other Space.Pair`2")]
    [InlineData("Named.Generic<Other>();", "Space.Named Space.Other")]
    [InlineData("System.GC.KeepAlive(typeof(delegate*<ref Named, Value*, Other>));", "Space.Named Space.Other Space.Value")]
    [InlineData("System.GC.KeepAlive(typeof(delegate* unmanaged[Cdecl, SuppressGCTransition]<Value*>));", "Space.Value")]
    [InlineData("System.GC.KeepAlive(typeof(Pair<T, M>));", "Space.Pair`2")]
    [InlineData("System.GC.KeepAlive(typeof(int[]));", "")]
    public void ReadsEveryTypeAnEntityNames(string statement, string expected)
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(assets.CompileUnsafeSource("Names", $$"""
            using Space;
            public static class Global { public static void Method() { } }
            namespace Space
            {
                public class Named { public static void Method() { } public static void Generic<T>() { } public static int Field; public class Inside { } }
                public class Other { }
                public struct Value { public int Part; }
                public class Pair<A, B> { }
            }
            public static unsafe class Holder<T> { public static void Run<M>() { {{statement}} } }
            """));

        var types = TypeEntityReaderTests.Read(assembly, "Holder`1").SelectMany(entity => Reader().Read(assembly, entity))
            .Where(type => type.Assembly == assembly.Identity).Select(static type => type.FullName).Distinct();

        Assert.Equal(expected, string.Join(' ', types.Order(StringComparer.Ordinal)));
    }

    // A body that is no CIL may give a row its table does not have.
    [Fact]
    public void ARowOfNoTableNamesNothing()
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(TypeEntityReaderTests.Patched(assets, [0x28, 0xFF, 0xFF, 0x00, 0x0A, 0x2A]));

        Assert.Empty(TypeEntityReaderTests.Read(assembly, "Holder").Where(static entity => entity.Kind == HandleKind.MemberReference)
            .SelectMany(entity => Reader().Read(assembly, entity)));
        Assert.Empty(Reader().Read(assembly, MetadataTokens.EntityHandle(0x08000001)));
        Assert.Empty(Reader().Read(assembly, MetadataTokens.EntityHandle(0x11000001)));
    }

    // A pinned type stands in a local's signature only, which no entity's name holds; the provider still answers for it.
    [Fact]
    public void ShapesNameNothingThemselves()
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(assets.CompileSource("Shapes", "public static class Holder { }"));
        var types = new NamedTypeCollector(assembly, new TypeDefinitionNameReader(), new TypeReferenceIdentityReader());

        Assert.Equal(default, types.GetPinnedType(default));
        Assert.Empty(types.Named);
    }

    // A signature may hold a specification where it holds a type, as a modifier's does; it names what the specification names.
    [Fact]
    public void ASpecificationInASignatureNamesItsTypes()
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(assets.CompileSource("Specified",
            "public class Named { } public static class Holder { public static object Make() => typeof(Named[]); }"));
        var types = new NamedTypeCollector(assembly, new TypeDefinitionNameReader(), new TypeReferenceIdentityReader());

        types.GetTypeFromSpecification(assembly.Reader, default, MetadataTokens.TypeSpecificationHandle(1), 0);

        Assert.Equal("Named", Assert.Single(types.Named).FullName);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        using var assets = TestAssets.Create();
        using var assembly = ManagedAssemblyTestFactory.Load(assets.CompileSource("Guards", "public static class Holder { }"));
        var definitions = new TypeDefinitionNameReader();
        var references = new TypeReferenceIdentityReader();
        Assert.Throws<ArgumentNullException>(() => new NamedTypeReader(null!, references));
        Assert.Throws<ArgumentNullException>(() => new NamedTypeReader(definitions, null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, default));
        Assert.Throws<ArgumentNullException>(() => new NamedTypeCollector(null!, definitions, references));
        Assert.Throws<ArgumentNullException>(() => new NamedTypeCollector(assembly, null!, references));
        Assert.Throws<ArgumentNullException>(() => new NamedTypeCollector(assembly, definitions, null!));
    }

    private static NamedTypeReader Reader() => new(new TypeDefinitionNameReader(), new TypeReferenceIdentityReader());
}
