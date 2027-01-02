// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness;

internal sealed record LinkedCorpusToolEnvironment(
    string? EmsdkRoot,
    string? NodePath,
    string? WasmToolsPath,
    string? Collector = null,
    string? GcStress = null,
    string? CheckMemory = null,
    string? BashPath = null)
{
    // The compiler's collector of the name a run gives, for the programs it links: one for a collector with generations
    // records its reference stores. Null for the default.
    public RuntimeCollector? ProgramCollector => string.IsNullOrEmpty(Collector)
        ? null
        : RuntimeCollector.All.FirstOrDefault(collector => string.Equals(collector.Name, Collector, StringComparison.OrdinalIgnoreCase));
}

// What each linked collector gives a fixture. Bump never collects, finalizes or
// clears weak references.
internal static class LinkedCorpusCollectorCapabilities
{
    public const OracleRuntimeCapabilities Collecting =
        OracleRuntimeCapabilities.GarbageCollection |
        OracleRuntimeCapabilities.Finalization |
        OracleRuntimeCapabilities.WeakReferenceClearing;

    public static OracleRuntimeCapabilities Of(string? collector) =>
        collector == "bump" ? OracleRuntimeCapabilities.None : Collecting;
}

internal interface ILinkedCorpusToolPathsProvider
{
    LinkedCorpusToolPaths Get();
}

internal sealed class LinkedCorpusToolPathsProvider(
    LinkedCorpusToolEnvironment environment) : ILinkedCorpusToolPathsProvider
{
    public LinkedCorpusToolPaths Get()
    {
        ArgumentNullException.ThrowIfNull(environment);
        var emsdk = RequireAbsolute(environment.EmsdkRoot, "NETWASM_EMSDK_ROOT");
        var node = RequireAbsolute(environment.NodePath, "NETWASM_NODE_PATH");
        var wasmTools = RequireAbsolute(
            environment.WasmToolsPath, "NETWASM_WASM_TOOLS_PATH");
        // Compact unless a run asks for another collector.
        var collector = string.IsNullOrEmpty(environment.Collector) ? "compact" : environment.Collector;
        if (collector is not ("compact" or "netwasm" or "netwasmgen" or "bump"))
        {
            throw new InvalidOperationException(
                "NETWASM_CORPUS_COLLECTOR must be compact, netwasm, netwasmgen or bump");
        }
        // NETWASM_CORPUS_GC_STRESS=1 runs every linked fixture under GC stress,
        // to qualify roots across the corpus.
        var gcStress = environment.GcStress switch
        {
            null or "" or "0" => false,
            "1" => true,
            _ => throw new InvalidOperationException("NETWASM_CORPUS_GC_STRESS must be 0 or 1"),
        };
        // NETWASM_CORPUS_CHECK_MEMORY=1 compiles every fixture in the checked mode's Memory setting, whose check only the
        // stress runtime has.
        gcStress |= environment.CheckMemory switch
        {
            null or "" or "0" => false,
            "1" => true,
            _ => throw new InvalidOperationException("NETWASM_CORPUS_CHECK_MEMORY must be 0 or 1"),
        };
        if (gcStress && collector == "bump")
        {
            throw new InvalidOperationException(
                "NETWASM_CORPUS_GC_STRESS and NETWASM_CORPUS_CHECK_MEMORY require a collecting collector");
        }
        return new(
            emsdk,
            Path.Combine(emsdk, "upstream", "bin", "wasm-merge"),
            Path.Combine(emsdk, "upstream", "bin", "wasm-ctor-eval"),
            Path.Combine(emsdk, "upstream", "bin", "wasm-opt"),
            wasmTools,
            node,
            collector,
            gcStress,
            TestBash.Resolve(environment.BashPath));
    }

    private static string RequireAbsolute(string? path, string name)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            throw new InvalidOperationException(
                $"{name} must identify an absolute linked-qualification tool path");
        }
        return Path.GetFullPath(path);
    }
}
