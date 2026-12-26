// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.FieldValues;

public sealed class UnconstructedTypeFinderTests
{
    // Leaf extends Node: an object of Leaf made without a constructor leaves both types' fields as they were.
    [Fact]
    public void FindsTheTypesAndTheirBases()
    {
        var program = ValidationTestData.Program();
        var finder = new UnconstructedTypeFinder(new Bases());
        Assert.Empty(finder.Find(program));
        Assert.Equal([Bases.Leaf, Bases.Node], finder.Find(program with { UninitializedObjectTypes = [Leaf, Node] }).Order(new ByToken()));
        Assert.Equal([Bases.Node],
            finder.Find(program with { Finalizers = ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty.Add(Node, Main) }));
    }

    private sealed class ByToken : IComparer<EntityKey>
    {
        public int Compare(EntityKey first, EntityKey second) => first.MetadataToken.CompareTo(second.MetadataToken);
    }

    private sealed class Bases : IBaseTypeChainReader
    {
        public static readonly EntityKey Leaf = new(new("Values"), 1);
        public static readonly EntityKey Node = new(new("Values"), 2);

        public IEnumerable<EntityKey> Read(CliTypeIdentity type) => type == ValueFlowFixtures.Leaf ? [Leaf, Node] : [Node];
    }
}
