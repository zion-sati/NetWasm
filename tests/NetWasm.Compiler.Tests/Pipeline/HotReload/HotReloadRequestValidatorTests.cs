// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class HotReloadRequestValidatorTests
{
    private static readonly CompilerOptions Options = EmissionFixtures.Options with
    {
        Optimization = FinalWasmOptimization.O0,
        HotReloadAssemblies = ["HotReloadRequest"],
    };

    [Fact]
    public void AnO0BuildOfItsOwnAssembliesIsAccepted()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("HotReloadRequest", "public static class EntryPoint { public static int Run(int value) => value; }");
        using var provider = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        using var lease = provider.GetRequiredService<IMetadataCompilationLoader>().Load(assembly, [assets.CoreLib]);

        new HotReloadRequestValidator().Validate(lease.Snapshot, Options);
        Assert.Equal("hot reload names assemblies the program does not have: Absent, Missing",
            Refusal(lease.Snapshot, Options with { HotReloadAssemblies = ["Missing", "HotReloadRequest", "Absent"] }));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnotherLevelIsRefused(FinalWasmOptimization level) =>
        Assert.Equal($"hot reload works only at optimization level O0; this build asks for {level}",
            Refusal(EmissionFixtures.Snapshot, Options with { Optimization = level }));

    [Fact]
    public void CodeSplittingIsRefused() =>
        Assert.Equal("hot reload and code splitting cannot be on in one build",
            Refusal(EmissionFixtures.Snapshot, Options with { CodeSplitting = true }));

    [Fact]
    public void ABarebonesModuleIsRefused() =>
        Assert.Equal("a barebones module has no hot reload",
            Refusal(EmissionFixtures.Snapshot, Options with { Barebones = true }));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("metadata", () => new HotReloadRequestValidator().Validate(null!, Options));
        Assert.Throws<ArgumentNullException>("options", () => new HotReloadRequestValidator().Validate(EmissionFixtures.Snapshot, null!));
    }

    private static string Refusal(MetadataCompilationSnapshot metadata, CompilerOptions options)
    {
        var diagnostic = Assert.Throws<CompilerException>(() => new HotReloadRequestValidator().Validate(metadata, options)).Diagnostic;
        Assert.Equal(DiagnosticCode.HotReload, diagnostic.Code);
        return diagnostic.Message;
    }
}
