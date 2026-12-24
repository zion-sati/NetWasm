// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class LookupReceiverReaderTests
{
    private readonly LookupWorld _world = new();

    [Fact]
    public void ReadsTheTypeTheCodeNames()
    {
        var box = _world.Type("Box");
        var made = CliTypeIdentity.GenericInstantiation(_world.Type("List", arity: 1), [LookupWorld.Int]);

        Assert.Equal(box, Read(box));
        Assert.Equal(made, Read(made));
    }

    // The members of a generic definition, or of a base type that is one, have no types to answer with.
    [Fact]
    public void ATypeWithOpenMembersIsNone()
    {
        var list = _world.Type("List", arity: 1);
        Assert.Null(Read(list));
        Assert.Null(Read(_world.Type("Numbers", list)));
        Assert.Null(Read(CliTypeIdentity.GenericParameter(method: false, 0)));
    }

    [Fact]
    public void AReceiverTheCodeDoesNotNameIsNone()
    {
        Assert.Null(Reader().Read(new LookupCode().Null().Name("Run").Null().Producers, 2, 0));
        Assert.Null(Reader().Read(new LookupCode().Name("Run").Add(CilOperation.Duplicate, pops: 1, pushes: 2).Null().Producers, 2, 0));
    }

    [Fact]
    public void RejectsMissingProducers() => Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, 0, 0));

    private CliTypeIdentity? Read(CliTypeIdentity type) => Reader().Read(new LookupCode().Type(type).Name("Run").Null().Producers, 3, 0);

    private LookupReceiverReader Reader() => new(new WorldChains(_world), _world);
}
