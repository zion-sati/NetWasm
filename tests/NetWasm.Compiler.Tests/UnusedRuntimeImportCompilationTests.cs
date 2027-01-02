// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The runtime is linked with its functions for value frames and strong handles only for a program that lists the feature,
// so a module that imports any of them has to list it, and one that does not must import none.
public sealed class UnusedRuntimeImportCompilationTests
{
    private const string Plain =
        """
        public static class EntryPoint
        {
            public static int Run(int value) => value * 3 + 1;
        }
        """;

    // The callee writes through the address, and is not inlined, so the local needs memory.
    private const string AddressTaken =
        """
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            private struct Pair { public long First; public long Second; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill(ref Pair pair, int value)
            {
                for (var index = 0; index < value; index++) { pair.First += index; pair.Second ^= pair.First; }
            }

            public static int Run(int value)
            {
                Pair pair = default;
                Fill(ref pair, value);
                return (int)(pair.First + pair.Second);
            }
        }
        """;

    // What a failed initializer threw is held by a handle, for the next use of the type.
    // The use sees that exception itself, as docs/spec-deviations.md says.
    private const string FailedInitializer =
        """
        using System;

        public static class EntryPoint
        {
            private static int given;

            private static class Broken
            {
                public static int Value;
                static Broken() { if (given != -1) throw new InvalidOperationException(); }
            }

            public static int Run(int value)
            {
                given = value;
                try { return Broken.Value + value; }
                catch (InvalidOperationException) { return value + 1; }
            }
        }
        """;

    // The sections other than code and exports that can name a function: globals, the start function and elements.
    private static readonly ImmutableArray<int> OtherSectionsNamingFunctions = [6, 8, 9];

    private static readonly ImmutableDictionary<string, string> FeatureOfImport = ImmutableDictionary<string, string>.Empty
        .Add(RuntimeAbi.RuntimeHandleGet, NetWasmRuntimeFeatureIds.StrongHandles)
        .Add(RuntimeAbi.RuntimeHandleNew, NetWasmRuntimeFeatureIds.StrongHandles)
        .Add(RuntimeAbi.RuntimeFramesUnwind, NetWasmRuntimeFeatureIds.ValueFrames)
        .Add(RuntimeAbi.RuntimeValueFrameEnter, NetWasmRuntimeFeatureIds.ValueFrames)
        .Add(RuntimeAbi.RuntimeValueFrameEnterMapped, NetWasmRuntimeFeatureIds.ValueFrames)
        .Add(RuntimeAbi.RuntimeValueFrameLeave, NetWasmRuntimeFeatureIds.ValueFrames)
        .Add(RuntimeAbi.RuntimeValueFrameLeaveMapped, NetWasmRuntimeFeatureIds.ValueFrames);

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AProgramWithoutValueFramesListsAndImportsNone(WasmTarget target) =>
        Assert.DoesNotContain(NetWasmRuntimeFeatureIds.ValueFrames, Features(Plain, target, edits: false));

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AProgramThatTakesALocalsAddressListsValueFrames(WasmTarget target) =>
        Assert.Contains(NetWasmRuntimeFeatureIds.ValueFrames, Features(AddressTaken, target, edits: false));

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AProgramWhoseInitializerCanFailListsStrongHandles(WasmTarget target) =>
        Assert.Contains(NetWasmRuntimeFeatureIds.StrongHandles, Features(FailedInitializer, target, edits: false));

    // An edit of the running program may be the first to use either.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AHotReloadBuildListsBoth(WasmTarget target)
    {
        var features = Features(Plain, target, edits: true);

        Assert.Contains(NetWasmRuntimeFeatureIds.StrongHandles, features);
        Assert.Contains(NetWasmRuntimeFeatureIds.ValueFrames, features);
    }

    // An import that stands in for others has a type of its own, and the module names it more than once.
    [Theory]
    [InlineData(Plain, 10, WasmTarget.Wasm32)]
    [InlineData(Plain, 10, WasmTarget.Wasm64)]
    [InlineData(AddressTaken, 5, WasmTarget.Wasm32)]
    [InlineData(AddressTaken, 5, WasmTarget.Wasm64)]
    [InlineData(FailedInitializer, 4, WasmTarget.Wasm32)]
    [InlineData(FailedInitializer, 4, WasmTarget.Wasm64)]
    public void TheModuleIsValidAndRuns(string source, int expected, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, source, target, edits: false);

        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
        Assert.DoesNotContain(WasmModuleInspection.ReadSectionIds(result.ApplicationModule),
            static section => OtherSectionsNamingFunctions.Contains(section));
        Assert.Equal(expected, CompilerTestSupport.ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 3, target, result.StaticDataEnd));
    }

    private static CompilationResult Compile(TestAssets assets, string source, WasmTarget target, bool edits)
    {
        var assembly = assets.CompileSource("ImportFixture", source);
        var options = new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target);
        // Hot reload is only for unoptimized builds.
        var reloading = options with { HotReloadAssemblies = ["ImportFixture"], Optimization = FinalWasmOptimization.O0 };
        return NetWasmCompiler.Compile(edits ? reloading : options);
    }

    // The features the module lists, which are those of the runtime's functions it imports.
    private static ImmutableArray<string> Features(string source, WasmTarget target, bool edits)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, source, target, edits);

        var imported = WasmModuleInspection.ReadFunctionImports(result.ApplicationModule)
            .Select(static import => FeatureOfImport.GetValueOrDefault(import.Name))
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(imported.Contains(NetWasmRuntimeFeatureIds.StrongHandles),
            result.RuntimeFeatures.Contains(NetWasmRuntimeFeatureIds.StrongHandles));
        Assert.Equal(imported.Contains(NetWasmRuntimeFeatureIds.ValueFrames),
            result.RuntimeFeatures.Contains(NetWasmRuntimeFeatureIds.ValueFrames));
        // The link rejects an import listed twice.
        Assert.Equal(result.FunctionImports.Length,
            result.FunctionImports.Select(static import => (import.Module, import.Name)).Distinct().Count());
        return result.RuntimeFeatures;
    }
}
