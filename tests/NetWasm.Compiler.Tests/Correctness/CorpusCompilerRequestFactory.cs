// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.TestInfrastructure;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness;

internal sealed record CorpusCompilerRequest(
    string EntryAssemblyPath,
    ImmutableArray<string> ReferencePaths,
    string EntryTypeName,
    string EntryMethodName,
    ImmutableArray<RequestedExport> Exports,
    WasmTarget Target,
    string? DiagnosticTracePath,
    ImmutableArray<string> SourcePaths,
    ImmutableDictionary<string, string> ReferenceAssemblyAliases,
    string? WitPath,
    string? WitWorld,
    string ModulePath,
    bool EmitStackTrace,
    string? MethodSymbolsPath,
    string? RuntimeLayoutPath,
    string? InteropManifestPath,
    bool StructuredDiagnostics = false,
    FinalWasmOptimization Optimization = FinalWasmOptimization.Oz,
    CompilerEntryPointKind EntryPointKind = CompilerEntryPointKind.RawFunction,
    // The collector the fixture is compiled for, by the compiler's name for it; null for the default.
    string? GarbageCollector = null,
    // The feature switches the compile folds; null for none.
    ImmutableDictionary<string, bool>? FeatureSwitches = null,
    string? CallReplacementsPath = null,
    ManagedCheckedMode CheckedMode = ManagedCheckedMode.Disabled,
    bool InlineProtectedMethods = false);

internal interface ICorpusCompilerRequestFactory
{
    CorpusCompilerRequest Create(
        CorpusCompilation compilation, WasmTarget target, string? tracePath,
        string modulePath, string? methodSymbolsPath,
        ImmutableArray<RequestedExport> exports,
        string? runtimeLayoutPath = null, string? interopManifestPath = null);
}

internal sealed class CorpusCompilerRequestFactory(
    CompilerCorrectnessEnvironment environment,
    IOracleModePolicyRegistry oracleModes,
    LinkedCorpusToolEnvironment? tools = null) : ICorpusCompilerRequestFactory
{
    // A run that names a collector (NETWASM_CORPUS_COLLECTOR) compiles every fixture for it, as a project that
    // sets NetWasmGarbageCollector does: a program for a collector with generations records its reference stores.
    private readonly string? _garbageCollector = string.IsNullOrEmpty(tools?.Collector)
        ? null
        : RuntimeCollector.All.FirstOrDefault(collector =>
            string.Equals(collector.Name, tools.Collector, StringComparison.OrdinalIgnoreCase))?.Name;

    // A run that checks memory (NETWASM_CORPUS_CHECK_MEMORY=1) compiles every fixture as one that asks for it.
    private readonly bool _checksMemory = tools?.CheckMemory == "1";

    public CorpusCompilerRequest Create(
        CorpusCompilation compilation, WasmTarget target, string? tracePath,
        string modulePath, string? methodSymbolsPath,
        ImmutableArray<RequestedExport> exports,
        string? runtimeLayoutPath = null, string? interopManifestPath = null)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        var aliases = oracleModes.Get(compilation.Fixture.OracleMode).ReferenceAssemblyAliases;
        foreach (var (sourceName, targetName) in compilation.Fixture.ReferenceAssemblyAliases)
        {
            if (aliases.TryGetValue(sourceName, out var existingTarget) &&
                !StringComparer.Ordinal.Equals(existingTarget, targetName))
            {
                throw new InvalidOperationException(
                    $"fixture alias '{sourceName}' conflicts with oracle alias '{existingTarget}'");
            }

            aliases = aliases.SetItem(sourceName, targetName);
        }

        ImmutableArray<string> sources = compilation.Sources.IsEmpty
            ? compilation.Profile == CilProfile.Emitted
                ? []
                : [Path.Combine(compilation.Directory, compilation.Fixture.Name + ".cs")]
            : [.. compilation.Sources.Select(source => source.Path)];
        return new(
            compilation.NetWasm.AssemblyPath,
            [.. TestAssets.WithFrameworkReferences(
                compilation.NetWasm.AssemblyPath,
                [environment.CoreLibPath, .. compilation.Fixture.NetWasmReferencePaths])],
            compilation.Fixture.EntryType,
            compilation.Fixture.WasmEntryMethod,
            exports, target, tracePath, sources, aliases,
            compilation.Fixture.RequiresReactor || compilation.Fixture.PlatformWorld
                ? Path.Combine(environment.RepositoryRoot, "wit", "netwasm-platform-1.0.0")
                : null,
            compilation.Fixture.RequiresReactor || compilation.Fixture.PlatformWorld
                ? "netwasm:platform/platform@1.0.0"
                : null,
            modulePath, compilation.EmitsStackTrace, methodSymbolsPath,
            runtimeLayoutPath, interopManifestPath,
            StructuredDiagnostics: true,
            Optimization: compilation.Fixture.Optimization,
            EntryPointKind: compilation.Fixture.CallbackEntry
                ? CompilerEntryPointKind.ManagedExecutable
                : CompilerEntryPointKind.RawFunction,
            GarbageCollector: _garbageCollector,
            FeatureSwitches: compilation.Fixture.FeatureSwitches.IsEmpty ? null : compilation.Fixture.FeatureSwitches,
            CallReplacementsPath: compilation.Fixture.CallReplacementsPath,
            CheckedMode: _checksMemory || compilation.Fixture.ChecksMemory ? ManagedCheckedMode.Memory : ManagedCheckedMode.Disabled,
            InlineProtectedMethods: compilation.Fixture.InlineProtectedMethods);
    }
}
