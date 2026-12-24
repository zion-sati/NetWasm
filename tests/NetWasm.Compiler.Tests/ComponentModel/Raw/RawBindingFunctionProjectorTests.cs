// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.ComponentModel.Raw;

public sealed class RawBindingFunctionProjectorTests
{
    private readonly IRawBindingFunctionProjector _projector =
        Assert.IsAssignableFrom<IRawBindingFunctionProjector>(new RawBindingFunctionProjector(new RawDeploymentTypeFormatter()));

    [Fact]
    public void ProjectsTheFunctionOfEachCallableImportNamedByItsDeploymentInterface()
    {
        var fixture = RawDeploymentFixture.Create();

        var application = Assert.Single(_projector.Project(fixture.Application));
        var runtime = Assert.Single(_projector.Project(fixture.Runtime));

        Assert.Equal("example:application/api@1.0.0", application.Interface);
        Assert.Equal("zeta", application.Name);
        Assert.Empty(application.Parameters);
        Assert.Empty(application.Results);
        Assert.Equal("example:runtime/api@1.0.0", runtime.Interface);
        Assert.Equal("alpha", runtime.Name);
        Assert.Equal("u32", Assert.Single(runtime.Parameters));
        Assert.Equal("s32", Assert.Single(runtime.Results));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("wrong-kind")]
    [InlineData("different-definition")]
    [InlineData("blank-interface")]
    public void RejectsALayoutWithoutItsSelectedWitIdentity(string defect)
    {
        var fixture = RawDeploymentFixture.Create();
        var plan = fixture.Application.Plan;
        var imports = plan.Selection.Catalog.Imports.ToBuilder();
        var declaration = Assert.IsType<RawWitImportDeclaration.Callable>(imports[fixture.ApplicationIdentity]);
        switch (defect)
        {
            case "missing":
                imports.Remove(fixture.ApplicationIdentity);
                break;
            case "wrong-kind":
                using (var json = JsonDocument.Parse("\"resource\""))
                {
                    imports[fixture.ApplicationIdentity] = new RawWitImportDeclaration.Resource(
                        declaration.InterfaceName,
                        declaration.DeploymentInterfaceName,
                        new(0, "resource", json.RootElement.Clone(), 0),
                        CanonicalAbiFunctionKind.ImportedResourceDrop);
                }
                break;
            case "different-definition":
                imports[fixture.ApplicationIdentity] = declaration with
                {
                    Definition = declaration.Definition with { Name = "replacement" },
                };
                break;
            case "blank-interface":
                imports[fixture.ApplicationIdentity] = declaration with { DeploymentInterfaceName = " " };
                break;
            default:
                throw new InvalidOperationException();
        }
        var catalog = plan.Selection.Catalog with { Imports = imports.ToImmutable() };
        var changed = RawDeploymentFixture.Validate(
            plan with { Selection = plan.Selection with { Catalog = catalog } },
            fixture.Application.ObservedImports);

        Assert.Throws<CompilerException>(() => _projector.Project(changed));
    }

    [Fact]
    public void RequiresATypeFormatter()
    {
        Assert.Throws<ArgumentNullException>(() => new RawBindingFunctionProjector(null!));
    }
}
