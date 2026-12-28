// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.MethodLookups;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedMethodObstacleFinderTests
{
    private const int Added = 0x06000009;

    [Fact]
    public void AMethodOnlyItsCallersRunIsNoObstacle() => Assert.Null(Find(static method => method));

    [Fact]
    public void AnEditThatAddsNothingIsNotLookedAt() => Assert.Null(Find(static method => method with { IsVirtual = true }, asking: "Library", added: []));

    [Fact]
    public void AMethodMoreThanItsCallersRunIsOne()
    {
        const string obstacle = "App:0x02000001::New is new, and more than the calls that name it run it";

        Assert.Equal(obstacle, Find(static method => method with { IsVirtual = true }));
        Assert.Equal("App:0x02000001::.cctor is new, and more than the calls that name it run it", Find(static method => method with { Name = ".cctor" }));
    }

    [Theory]
    [MemberData(nameof(EditedMethodFixtures.HostEntries), MemberType = typeof(EditedMethodFixtures))]
    public void OneThatAHostCallsIsOne(string entry) => Assert.Equal("App:0x02000001::New is new, and more than the calls that name it run it",
        Find(method => EditedMethodFixtures.Enter(method, entry)));

    // Every assembly of the program is asked: a library's generic method can look one of its type argument's methods up.
    [Fact]
    public void AMethodWhoseNameIsLookedUpMayBeFound() => Assert.Equal(
        "App:0x02000001::New is new, and Library may look a method up by a name an edit adds",
        Find(static method => method, asking: "Library"));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new AddedMethodObstacleFinder(new AddedDefinitionReader(), new Lookups(null));

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
        Assert.Throws<ArgumentNullException>("definitions", () => new AddedMethodObstacleFinder(null!, new Lookups(null)));
        Assert.Throws<ArgumentNullException>("lookups", () => new AddedMethodObstacleFinder(new AddedDefinitionReader(), null!));
    }

    private static string? Find(Func<MethodDefinitionModel, MethodDefinitionModel> change, string? asking = null, int[]? added = null)
    {
        using var assets = TestAssets.Create();
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        using var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(
            assets.CompileSource("App", "public static class C { }"), [assets.CoreLib]);
        var changes = new CompilationInputChanges([new("App", AssemblyInputChange.Extended, []) { Added = [.. added ?? [Added]] },
            new("System.Private.CoreLib", AssemblyInputChange.Unchanged, [])], 0);
        var method = EditedMethodFixtures.Method(Added).Definition with { Name = "New" };
        return new AddedMethodObstacleFinder(new AddedDefinitionReader(), new Lookups(asking)).Find(
            new(EmissionFixtures.Options with { HotReloadAssemblies = ["App"] }, lease.Snapshot, null!,
                StageFixtures.Inputs with { Changes = changes }),
            EditedMethodFixtures.Metadata(methods: new Methods(change(method))));
    }

    private sealed class Methods(MethodDefinitionModel method) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == method.Key ? method : throw new KeyNotFoundException();
    }

    // Every edit but one that adds nothing asks for its method's name in the program's assemblies.
    private sealed class Lookups(string? asking) : INamedMemberLookupFinder
    {
        public AssemblyIdentity? Find(IReadOnlyCollection<ManagedAssembly> assemblies, MemberLookup lookup)
        {
            Assert.Equal(2, assemblies.Count);
            Assert.Contains("App", assemblies.Select(static assembly => assembly.Identity.Name));
            Assert.Equal(MemberLookup.Method, lookup.Operation);
            Assert.Equal(["New"], lookup.Names);
            return asking is null ? null : new(asking);
        }
    }
}
