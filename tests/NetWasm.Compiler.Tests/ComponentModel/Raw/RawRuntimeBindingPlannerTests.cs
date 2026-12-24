// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.ComponentModel.Raw;

public sealed class RawRuntimeBindingPlannerTests
{
    [Fact]
    public void PlansOnlyTheObservationsTheRuntimeOwns()
    {
        var fixture = RawDeploymentFixture.Create();

        var planned = Planner(fixture).Plan(fixture.Application, "runtime.wit", "runtime");

        Assert.Same(fixture.Runtime, planned);
        Assert.Equal(fixture.RuntimeIdentity, Assert.Single(fixture.Plans.Request!.FinalImports));
        Assert.Equal(fixture.RuntimeIdentity, Assert.Single(fixture.Signatures.Request!.ObservedImports).Identity);
        Assert.Same(fixture.Catalogs.Catalog.Document, fixture.Plans.Request.Catalog.Document);
    }

    [Fact]
    public void ReadsTheDocumentOfTheNamedWorld()
    {
        var fixture = RawDeploymentFixture.Create();

        Planner(fixture).Plan(fixture.Application, "runtime.wit", "runtime");

        Assert.Equal("runtime", fixture.Documents.World);
        Assert.Equal("runtime.wit", fixture.Documents.Path);
    }

    [Fact]
    public void ADocumentTheReaderDoesNotReturnIsRejected()
    {
        var fixture = RawDeploymentFixture.Create();
        var planner = new RawRuntimeBindingPlanner(
            new RawDeploymentDocumentReader(null!), fixture.Catalogs, fixture.Plans, fixture.Signatures, new WitWorldSelector(new WitWorldSpecifierFormatter()));

        Assert.Throws<ArgumentNullException>(() => planner.Plan(fixture.Application, "runtime.wit", "runtime"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void RequiresEveryCollaborator(int missing)
    {
        var fixture = RawDeploymentFixture.Create();

        Assert.Throws<ArgumentNullException>(() => new RawRuntimeBindingPlanner(
            missing == 0 ? null! : fixture.Documents,
            missing == 1 ? null! : fixture.Catalogs,
            missing == 2 ? null! : fixture.Plans,
            missing == 3 ? null! : fixture.Signatures,
            missing == 4 ? null! : new WitWorldSelector(new WitWorldSpecifierFormatter())));
    }

    private static IRawRuntimeBindingPlanner Planner(RawDeploymentFixture fixture) =>
        Assert.IsAssignableFrom<IRawRuntimeBindingPlanner>(
            new RawRuntimeBindingPlanner(fixture.Documents, fixture.Catalogs, fixture.Plans, fixture.Signatures, new WitWorldSelector(new WitWorldSpecifierFormatter())));
}
