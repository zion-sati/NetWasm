// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedMethodObstacleFinderTests
{
    private const int Added = 0x06000009;

    [Fact]
    public void AMethodOnlyItsCallersRunIsNoObstacle() => Assert.Null(Find(static method => method));

    [Fact]
    public void AnEditThatAddsNothingIsNotLookedAt() => Assert.Null(Find(static method => method with { Name = ".cctor" }, added: [], type: ("", "<Module>")));

    // ChangedOverrideReader looks at it.
    [Fact]
    public void AnOverrideIsNone() => Assert.Null(Find(static method => method with { IsVirtual = true }));

    // Of a class it runs when new code uses a field it gives a value; the module's runs as the program starts.
    [Theory]
    [InlineData("", "Plain", null)]
    [InlineData("App", "<Module>", null)]
    [InlineData("", "<Module>", "App:0x02000001::.cctor is new, and more than the calls that name it run it")]
    public void AStaticConstructorIsOneOnlyOfTheModule(string space, string type, string? obstacle) =>
        Assert.Equal(obstacle, Find(static method => method with { Name = ".cctor" }, type: (space, type)));

    [Theory]
    [MemberData(nameof(EditedMethodFixtures.HostEntries), MemberType = typeof(EditedMethodFixtures))]
    public void OneThatAHostCallsIsOne(string entry) => Assert.Equal("App:0x02000001::New is new, and more than the calls that name it run it",
        Find(method => EditedMethodFixtures.Enter(method, entry)));

    [Fact]
    public void ANewTypeBringsItsMethods()
    {
        Assert.Null(Find(static method => method, added: [Added, 0x02000001]));
        Assert.Null(Find(static method => method with { Name = ".cctor" }, added: [Added, 0x02000001]));
        Assert.NotNull(Find(method => EditedMethodFixtures.Enter(method, "JSExport"), added: [Added, 0x02000001]));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new AddedMethodObstacleFinder(new AddedDefinitionReader());

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
        Assert.Throws<ArgumentNullException>("definitions", () => new AddedMethodObstacleFinder(null!));
    }

    private static string? Find(Func<MethodDefinitionModel, MethodDefinitionModel> change, int[]? added = null, (string Space, string Name)? type = null)
    {
        var changes = new CompilationInputChanges([new("App", AssemblyInputChange.Extended, []) { Added = [.. added ?? [Added]] }], 0);
        var method = EditedMethodFixtures.Method(Added).Definition with { Name = "New" };
        return new AddedMethodObstacleFinder(new AddedDefinitionReader()).Find(
            new(EmissionFixtures.Options, EmissionFixtures.Snapshot, null!, StageFixtures.Inputs with { Changes = changes }),
            EditedMethodFixtures.Metadata(EmissionFixtures.Fake<ITypeRepository>((_, given) => new TypeDefinitionModel((EntityKey)given![0]!, type?.Space ?? "", type?.Name ?? "Plain", false, [], [])),
                new Methods(change(method))));
    }

    private sealed class Methods(MethodDefinitionModel method) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == method.Key ? method : throw new KeyNotFoundException();
    }
}
