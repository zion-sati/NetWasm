// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class HostObjectReaderTests
{
    private readonly Definitions _definitions = new();
    private readonly ReachabilityRequirements _into = new();

    [Theory]
    [InlineData("JSObject")]
    [InlineData("JSSubscription")]
    public void AJavaScriptObjectIsWrappedByTheBoundary(string name)
    {
        var type = ImportFixtures.Named("System.Runtime.InteropServices.JavaScript", name);

        Reader().Read(type, _into);

        Assert.Equal([ImportFixtures.Key(3001)], _into.Types);
        Assert.Equal([type], _into.AllocatedTypes);
        Assert.Empty(_into.ConstructedTypes);
        Assert.Equal(ManagedExceptionKind.OutOfMemory, Assert.Single(_into.Exceptions).Kind);
    }

    [Fact]
    public void AnyOtherTypeAsksNothing()
    {
        Reader().Read(ImportFixtures.Text, _into);

        Assert.Empty(_definitions.Asked);
        Assert.Empty(_into.AllocatedTypes);
    }

    [Fact]
    public void CollaboratorsAreRequired() =>
        Assert.Equal("typeDefinitions", Assert.Throws<ArgumentNullException>(() => new HostObjectReader(null!)).ParamName);

    private HostObjectReader Reader() => new HostObjectReader(_definitions);
}
