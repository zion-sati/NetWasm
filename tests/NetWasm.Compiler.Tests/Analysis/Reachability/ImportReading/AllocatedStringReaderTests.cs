// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class AllocatedStringReaderTests
{
    [Fact]
    public void AddsTheStringTypeAsAllocated()
    {
        var types = new NamedTypes();
        var into = new ReachabilityRequirements();
        var reader = new AllocatedStringReader(types);

        reader.Read(into);

        Assert.Equal(["System.String"], types.Asked);
        Assert.Equal([ImportFixtures.Key(2001)], into.Types);
        Assert.Equal(ImportFixtures.Named("System", "String"), Assert.Single(into.AllocatedTypes));
        Assert.Empty(into.ConstructedTypes);
    }

    [Fact]
    public void CollaboratorsAreRequired() =>
        Assert.Equal("typeFinder", Assert.Throws<ArgumentNullException>(() => new AllocatedStringReader(null!)).ParamName);
}
