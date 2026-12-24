// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class LookupTypeChainReaderTests
{
    private readonly LookupWorld _world = new();

    [Fact]
    public void ReadsTheTypeThenItsBases()
    {
        var root = _world.Type("Root");
        var list = CliTypeIdentity.GenericInstantiation(_world.Type("List", arity: 1), [LookupWorld.Int]);
        _world.Derive(list, root);
        var leaf = _world.Type("Leaf", list);

        Assert.Equal([leaf, list, root], new LookupTypeChainReader(_world).Read(leaf));
        Assert.Equal([LookupWorld.Int], new LookupTypeChainReader(_world).Read(LookupWorld.Int));
    }

    // An array lists no members of its own.
    [Fact]
    public void AnArrayIsWalkedFromItsBase()
    {
        var root = _world.Type("Array");
        var array = CliTypeIdentity.SzArray(root);
        _world.Derive(array, root);

        Assert.Equal([root], new LookupTypeChainReader(_world).Read(array));
    }

    [Fact]
    public void RejectsAMissingType() => Assert.Throws<ArgumentNullException>(() => new LookupTypeChainReader(_world).Read(null!));
}
