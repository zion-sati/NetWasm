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

public sealed class TypeNameReceiverFinderTests
{
    [Fact]
    public void ItIsTheCoreLibrarysMethodThatTakesAFileAndItsLength()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("Receiver", "public static class EntryPoint { public static int Run(int value) => value; }");
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        using var loaded = services.GetRequiredService<IMetadataCompilationLoader>().Load(assembly, [assets.CoreLib]);
        var metadata = loaded.Snapshot;

        var receiver = services.GetRequiredService<ITypeNameReceiverFinder>().Find(metadata);

        var method = metadata.Methods.Single(method => method.Key == receiver);
        Assert.Equal(("AddTypeSymbols", true, 2), (method.Name, method.IsStatic, method.Signature.ParameterTypes.Length));
    }

    [Fact]
    public void NeedsItsRepositoriesAndMetadata()
    {
        var types = EmissionFixtures.Fake<ITypeFinderFactory>(static (_, _) => null);
        var methods = EmissionFixtures.Fake<IMethodRepositoryFactory>(static (_, _) => null);
        Assert.Throws<ArgumentNullException>("types", () => new TypeNameReceiverFinder(null!, methods));
        Assert.Throws<ArgumentNullException>("methods", () => new TypeNameReceiverFinder(types, null!));
        Assert.Throws<ArgumentNullException>("metadata", () => new TypeNameReceiverFinder(types, methods).Find(null!));
    }
}
