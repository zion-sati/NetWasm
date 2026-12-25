// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedMethodObstacleFinderTests
{
    private const int Added = 0x06000009;

    [Fact]
    public void AMethodOnlyItsCallersRunIsNoObstacle() => Assert.Null(Find(static method => method));

    [Fact]
    public void AnEditThatAddsNothingIsNotLookedAt() => Assert.Null(Find(static method => method with { IsVirtual = true }, lookups: true, added: []));

    [Fact]
    public void AMethodMoreThanItsCallersRunIsOne()
    {
        const string obstacle = "App:0x02000001::New is new, and more than the calls that name it run it";

        Assert.Equal(obstacle, Find(static method => method with { IsVirtual = true }));
        Assert.Equal("App:0x02000001::.cctor is new, and more than the calls that name it run it", Find(static method => method with { Name = ".cctor" }));
    }

    // Only the assemblies hot reload changes are asked: no other can mean a method an edit adds.
    [Fact]
    public void AProgramThatLooksMethodsUpByNameMayFindIt() =>
        Assert.Equal("App:0x02000001::New is new, and App looks methods up by name", Find(static method => method, lookups: true));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new AddedMethodObstacleFinder(new Lookups(false));

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
        Assert.Throws<ArgumentNullException>("lookups", () => new AddedMethodObstacleFinder(null!));
    }

    private static string? Find(Func<MethodDefinitionModel, MethodDefinitionModel> change, bool lookups = false, int[]? added = null)
    {
        using var assets = TestAssets.Create();
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        using var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(
            assets.CompileSource("App", "public static class C { }"), [assets.CoreLib]);
        var changes = new CompilationInputChanges([new("App", AssemblyInputChange.Extended, []) { Added = [.. added ?? [Added]] },
            new("System.Private.CoreLib", AssemblyInputChange.Unchanged, [])], 0);
        var method = EditedMethodFixtures.Method(Added).Definition with { Name = "New" };
        return new AddedMethodObstacleFinder(new Lookups(lookups)).Find(
            new(EmissionFixtures.Options with { HotReloadAssemblies = ["App"] }, lease.Snapshot, null!,
                StageFixtures.Inputs with { Changes = changes }),
            EditedMethodFixtures.Metadata(methods: new Methods(change(method))));
    }

    private sealed class Methods(MethodDefinitionModel method) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == method.Key ? method : throw new KeyNotFoundException();
    }

    private sealed class Lookups(bool finds) : IMethodLookupReferenceFinder
    {
        public bool Finds(MetadataReader assembly)
        {
            Assert.Equal("App", assembly.GetString(assembly.GetAssemblyDefinition().Name));
            return finds;
        }
    }
}
