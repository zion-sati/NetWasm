// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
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

public sealed class ReturnedMethodObstacleFinderTests
{
    private const int Changed = 0x06000009;

    [Fact]
    public void AMethodOnlyItsCallersRunIsNoObstacle() => Assert.Null(Find(static method => method));

    // One the last compile knew may be an export and be looked up: the program was compiled with it.
    [Fact]
    public void AMethodThatWasThereIsNotLookedAt()
    {
        Assert.Null(Find(static method => method with { NativeCallback = new([], null, false, false) }, asking: "Library", last: [Changed]));
        Assert.Null(Find(static method => method with { NativeCallback = new([], null, false, false) }, asking: "Library", detail: false));
        Assert.Null(Find(static method => method with { NativeCallback = new([], null, false, false) }, asking: "Library", assembly: "Other"));
    }

    [Theory]
    [MemberData(nameof(EditedMethodFixtures.HostEntries), MemberType = typeof(EditedMethodFixtures))]
    public void OneThatAHostCallsIsOne(string entry) => Assert.Equal("App:0x02000001::New is back, and a host can call it",
        Find(method => EditedMethodFixtures.Enter(method, entry)));

    [Fact]
    public void OneWhoseNameIsLookedUpMayBeFound() => Assert.Equal(
        "App:0x02000001::New is back, and Library may look a method up by the name of one that is", Find(static method => method, asking: "Library"));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new ReturnedMethodObstacleFinder(new Lookups(null));

        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(new(EmissionFixtures.Options, null!, null!, StageFixtures.Inputs), null!));
        Assert.Throws<ArgumentNullException>("lookups", () => new ReturnedMethodObstacleFinder(null!));
    }

    private static string? Find(Func<MethodDefinitionModel, MethodDefinitionModel> change, string? asking = null, int[]? last = null, bool detail = true, string assembly = "App")
    {
        using var assets = TestAssets.Create();
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        using var lease = services.GetRequiredService<IMetadataCompilationLoader>().Load(
            assets.CompileSource("App", "public static class C { }"), [assets.CoreLib]);
        var previous = new CompilationInputs([new(assembly, new(1, 1), detail
            ? new(new(2, 2), (last ?? []).ToFrozenDictionary(static token => token, static _ => new InputFingerprint(3, 3)))
            : null)]);
        var method = EditedMethodFixtures.Method(Changed).Definition with { Name = "New" };
        return new ReturnedMethodObstacleFinder(new Lookups(asking)).Find(
            new(EmissionFixtures.Options with { HotReloadAssemblies = ["App"] }, lease.Snapshot, null!,
                StageFixtures.Inputs with { Previous = previous, Changes = new([new("App", AssemblyInputChange.BodiesChanged, [Changed])], 0) }),
            EditedMethodFixtures.Metadata(methods: new Methods(change(method))));
    }

    private sealed class Methods(MethodDefinitionModel method) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == method.Key ? method : throw new KeyNotFoundException();
    }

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
