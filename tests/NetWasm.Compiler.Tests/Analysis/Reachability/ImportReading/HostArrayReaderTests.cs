// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class HostArrayReaderTests
{
    private readonly NamedTypes _types = new();
    private readonly ReachabilityRequirements _into = new();

    [Fact]
    public void AnArrayOfTheHostsValuesIsMadeByTheBoundary()
    {
        Reader().Read(ImportFixtures.Bytes, _into);

        Assert.Equal([ImportFixtures.Bytes], _into.AllocatedTypes);
        Assert.Equal([ImportFixtures.Bytes], _into.ConstructedTypes);
        Assert.Equal(["System.Array", "System.Byte"], _types.Asked);
        Assert.Equal([ImportFixtures.Key(2001), ImportFixtures.Key(2002)], _into.Types);
        Assert.Equal(ManagedExceptionKind.OutOfMemory, Assert.Single(_into.Exceptions).Kind);
    }

    [Fact]
    public void AnyOtherTypeAsksNothing()
    {
        Reader().Read(ImportFixtures.Integer, _into);

        Assert.Empty(_types.Asked);
        Assert.Empty(_into.AllocatedTypes);
        Assert.Empty(_into.Exceptions);
    }

    [Fact]
    public void CollaboratorsAreRequired() =>
        Assert.Equal("typeFinder", Assert.Throws<ArgumentNullException>(() => new HostArrayReader(null!)).ParamName);

    private HostArrayReader Reader() => new HostArrayReader(_types);
}
