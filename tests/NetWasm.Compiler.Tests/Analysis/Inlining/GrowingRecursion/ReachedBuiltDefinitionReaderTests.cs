// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.GenericCycles.CycleFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.GrowingRecursion;

public sealed class ReachedBuiltDefinitionReaderTests
{
    private static readonly MethodInstanceModel Deep = Instance(Definition(1, "Deep"), Int);
    private static readonly MethodInstanceModel Next = Instance(Definition(2, "Next"), Int);
    private static readonly MethodInstanceModel Make = Instance(Definition(3, "Make"), Int);
    private static readonly MethodInstanceModel Other = Instance(Definition(4, "Other"), Int);

    private readonly Own _own = new();

    // Deep calls Next and itself, Next calls Make and Deep, and Make builds the type.
    [Fact]
    public void WhatTheCalleesBuildIsBuiltHoweverTheyCallEachOther()
    {
        _own.Built[Deep.Definition.Key] = new(new HashSet<CliTypeIdentity>(), new HashSet<EntityKey> { Next.Definition.Key }, [Next, Deep]);
        _own.Built[Next.Definition.Key] = new(new HashSet<CliTypeIdentity> { Long }, new HashSet<EntityKey>(), [Make, Deep]);
        _own.Built[Make.Definition.Key] = new(new HashSet<CliTypeIdentity> { Int }, new HashSet<EntityKey> { Other.Definition.Key }, []);

        var built = new ReachedBuiltDefinitionReader(_own).Read(Deep);

        Assert.Equal([Int, Long], built.Types.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal));
        Assert.Equal([Next.Definition.Key, Other.Definition.Key], built.Methods.OrderBy(static method => method.MetadataToken));
        Assert.Equal([Deep, Next, Make], built.Callees);
        Assert.Equal([Deep, Next, Make], _own.Asked);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new ReachedBuiltDefinitionReader(null!));
        Assert.Throws<ArgumentNullException>(() => new ReachedBuiltDefinitionReader(_own).Read(null!));
    }

    private sealed class Own : IBuiltDefinitionReader
    {
        public Dictionary<EntityKey, BuiltDefinitions> Built { get; } = [];

        public List<MethodInstanceModel> Asked { get; } = [];

        public BuiltDefinitions Read(MethodInstanceModel method)
        {
            Asked.Add(method);
            return Built[method.Definition.Key];
        }
    }
}
