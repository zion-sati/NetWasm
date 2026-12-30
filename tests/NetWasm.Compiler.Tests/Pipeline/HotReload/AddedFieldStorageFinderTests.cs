// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class AddedFieldStorageFinderTests
{
    [Fact]
    public void TheyAreTheCoreLibrarysThatNeedNoTypeOfAField()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("Storage", "public static class EntryPoint { public static int Run(int value) => value; }");
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        using var loaded = services.GetRequiredService<IMetadataCompilationLoader>().Load(assembly, [assets.CoreLib]);
        var metadata = loaded.Snapshot;

        var storage = services.GetRequiredService<IAddedFieldStorageFinder>().Find(metadata);

        Assert.Equal(["Bytes", "Find", "Look"], metadata.Methods.Where(method => storage.Contains(method.Key)).Select(static method => method.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void NeedsItsRepositoriesAndMetadata()
    {
        var types = EmissionFixtures.Fake<ITypeFinderFactory>(static (_, _) => null);
        var methods = EmissionFixtures.Fake<IMethodRepositoryFactory>(static (_, _) => null);
        Assert.Throws<ArgumentNullException>("types", () => new AddedFieldStorageFinder(null!, methods));
        Assert.Throws<ArgumentNullException>("methods", () => new AddedFieldStorageFinder(types, null!));
        Assert.Throws<ArgumentNullException>("metadata", () => new AddedFieldStorageFinder(types, methods).Find(null!));
    }
}
