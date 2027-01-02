// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Runtime.Pack.Materialization;

namespace NetWasm.Runtime.Pack.Planning;

/// <summary>
/// Reuses desktop runtime memory and linker policy over manifest JSON.
/// Returned paths are absolute Unix virtual paths; planning opens no files.
/// </summary>
public static class RuntimeLinkPlanner
{
    public static RuntimeLinkPlan Plan(RuntimeLinkPlanRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateVirtualPath(request.AssetRoot);
        ValidateVirtualPath(request.OutputPath);
        var manifest = new RuntimePackManifestParser().Parse(request.ManifestJson);
        if (!Enum.IsDefined(request.Optimization))
        {
            throw new ArgumentOutOfRangeException(nameof(request));
        }
        var policies = new RuntimeOptimizationPolicyResolver();
        var target = new RuntimePackTargetSelector(policies).Select(
            manifest, request.Target, request.GarbageCollector, request.Optimization);
        var layout = new RuntimeMemoryLayoutCalculator(new RuntimeMemoryPlanBuilder()).Calculate(new(
            target, manifest.WasmPageSize, request.ApplicationStaticDataEnd,
            request.InitialHeapSizeBytes, request.MaximumMemorySizeBytes)
        { GlobalBaseAlignmentBytes = request.GlobalBaseAlignmentBytes });
        if (request.SystemLibraries.IsDefault ||
            request.SystemLibraries.Length != target.SystemLibraries.Names.Length)
        {
            throw new InvalidOperationException("The resolved Emscripten system-library closure is incomplete.");
        }

        for (var index = 0; index < request.SystemLibraries.Length; index++)
        {
            ValidateVirtualPath(request.SystemLibraries[index].Path);
            if (!request.SystemLibraries[index].Path.EndsWith(
                    "/" + target.SystemLibraries.Names[index], StringComparison.Ordinal) ||
                !string.Equals(request.SystemLibraries[index].Sha256,
                    target.SystemLibraries.Assets[index].Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The resolved Emscripten system-library closure is invalid.");
            }
        }

        var systemLibraryPaths = request.SystemLibraries.Select(asset => asset.Path).ToImmutableArray();
        if (request.NativeImports.IsDefault || request.NativeLibraries.IsDefault)
        {
            throw new InvalidOperationException("The native link-plan inputs must be initialized.");
        }
        var nativeImports = request.NativeImports.Select(import => new RuntimeNativeImport(
            import.LibraryName,
            import.EntryPoint,
            import.Parameters.Select(MapNativeType).ToImmutableArray(),
            import.ReturnType is { } result ? MapNativeType(result) : null)).ToImmutableArray();
        // The selector takes the host's full paths, which on Windows start with a drive.
        var nativePaths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var library in request.NativeLibraries)
        {
            ValidateVirtualPath(library.Path);
            nativePaths[Path.GetFullPath(library.Path)] = WithSingleSeparators(library.Path);
        }
        var nativeLibraries = request.NativeLibraries.Select(library => new RuntimeNativeLibrary(
            library.LibraryName,
            library.Target,
            Path.GetFullPath(library.Path),
            library.Sha256)).ToImmutableArray();
        // Imports of the C library are the runtime's own exports (RuntimeSystemImportPartitioner).
        var imports = new RuntimeSystemImportPartitioner().Partition(nativeImports);
        var nativeBindings = new RuntimeNativeProviderSelector().Select(new(
            request.Target,
            imports.NativeImports,
            nativeLibraries));
        var exportPlan = new RuntimeLinkExportPlanBuilder().Build(new(
            manifest.Exports,
            nativeBindings)
        {
            RuntimeFeatures = request.RuntimeFeatures,
            SystemExports = imports.SystemExports,
        });
        var link = new RuntimeLinkRequest(
            manifest, target, new RuntimeLinkMemoryLimits(layout.RuntimeGlobalBase, layout.InitialMemorySizeBytes,
                layout.MaximumMemorySizeBytes), request.AssetRoot, systemLibraryPaths, request.OutputPath)
        {
            RuntimeFeatures = request.RuntimeFeatures,
            NativeBindings = nativeBindings,
            SystemExports = imports.SystemExports,
        };
        var arguments = new RuntimeLinkArgumentBuilder(new RuntimeLinkExportPlanBuilder()).Build(link);
        var runtimeInput = new RuntimeLinkPlanAsset(
            request.AssetRoot.TrimEnd('/') + "/" + target.RuntimeArchive.Path.Replace('\\', '/'),
            target.RuntimeArchive.Sha256);
        var collectorInput = ResolveInput(request.AssetRoot, target.CollectorArchive);
        // A browser link is never a plain core module's: it takes the WASI platform functions.
        var platformArchive = (target.PlatformArchives ??
            throw new InvalidOperationException("The NetWasm runtime platform archives are missing.")).Wasi;
        var platformInput = ResolveInput(request.AssetRoot, platformArchive);
        var allowedUndefinedInput = ResolveInput(
            request.AssetRoot, target.AllowedUndefinedSymbols);
        var nativeInputs = nativeBindings.Select(binding => binding.Provider)
            .DistinctBy(provider => provider.Path, StringComparer.Ordinal)
            .Select(provider => new RuntimeLinkPlanAsset(nativePaths[provider.Path], provider.Sha256));
        // A browser link takes the stand-ins too: like a component's, its module has no Emscripten JavaScript.
        var emscriptenArchives = target.EmscriptenArchives is { } emscripten
            ? ImmutableArray.Create(emscripten.Support, emscripten.StandIns)
            : [];
        var emscriptenInputs = emscriptenArchives.Select(asset => ResolveInput(request.AssetRoot, asset));
        var inputs = ImmutableArray.Create(runtimeInput, collectorInput, allowedUndefinedInput, platformInput)
            .AddRange(nativeInputs)
            .AddRange(request.SystemLibraries)
            .AddRange(emscriptenInputs);
        if (inputs.Any(asset => asset.Path == request.OutputPath))
        {
            throw new ArgumentException("The runtime output cannot overwrite a runtime input.", nameof(request));
        }

        // The existing builder canonicalizes paths using the host platform.
        // Map only those path values back to MEMFS names; every flag/order is unchanged.
        var paths = new Dictionary<string, string>(nativePaths, StringComparer.Ordinal);
        paths[Path.GetFullPath(Path.Combine(Path.GetFullPath(request.AssetRoot), target.RuntimeArchive.Path))] = runtimeInput.Path;
        paths[Path.GetFullPath(Path.Combine(
            Path.GetFullPath(request.AssetRoot), target.CollectorArchive.Path))] =
            collectorInput.Path;
        paths[Path.GetFullPath(Path.Combine(
            Path.GetFullPath(request.AssetRoot), platformArchive.Path))] =
            platformInput.Path;
        paths[Path.GetFullPath(Path.Combine(
            Path.GetFullPath(request.AssetRoot), target.AllowedUndefinedSymbols.Path))] =
            allowedUndefinedInput.Path;
        foreach (var systemLibrary in request.SystemLibraries)
        {
            paths[Path.GetFullPath(systemLibrary.Path)] = systemLibrary.Path;
        }
        foreach (var asset in emscriptenArchives)
        {
            paths[Path.GetFullPath(Path.Combine(Path.GetFullPath(request.AssetRoot), asset.Path))] =
                ResolveInput(request.AssetRoot, asset).Path;
        }
        paths[Path.GetFullPath(request.OutputPath)] = request.OutputPath;
        var virtualArguments = arguments.Select(argument => MapPathArgument(argument, paths))
            .ToImmutableArray();
        var optimizationArguments = new RuntimeOptimizationArgumentBuilder(policies)
            .Build(new(target, request.OutputPath, request.Optimization)
            {
                RuntimeGlobalBase = layout.RuntimeGlobalBase,
            })
            .Select(argument => MapPathArgument(argument, paths))
            .ToImmutableArray();
        var cache = new RuntimeMaterializationCacheDescriptorBuilder().Build(new(
            target.Target,
            request.Optimization,
            manifest.RuntimeAbi,
            manifest.Provenance.ToolchainFingerprint,
            layout.RuntimeGlobalBase,
            layout.HeapBase,
            layout.InitialMemorySizeBytes,
            layout.MaximumMemorySizeBytes,
            virtualArguments,
            optimizationArguments,
            inputs));
        return new(virtualArguments, optimizationArguments, inputs, manifest.RuntimeAbi,
            manifest.Provenance.ToolchainFingerprint,
            layout.RuntimeGlobalBase, layout.HeapBase, layout.InitialMemorySizeBytes,
            layout.MaximumMemorySizeBytes, cache)
        {
            GarbageCollector = target.GarbageCollector,
            InternalRuntimeExports =
            [
                .. exportPlan.InternalExports.Select(export =>
                    new RuntimeLinkPlanExport(export.Name, export.Kind)),
            ],
        };
    }

    private static RuntimeNativeValueType MapNativeType(RuntimeLinkPlanNativeValueType value) => value switch
    {
        RuntimeLinkPlanNativeValueType.I32 => RuntimeNativeValueType.I32,
        RuntimeLinkPlanNativeValueType.I64 => RuntimeNativeValueType.I64,
        RuntimeLinkPlanNativeValueType.F32 => RuntimeNativeValueType.F32,
        RuntimeLinkPlanNativeValueType.F64 => RuntimeNativeValueType.F64,
        _ => throw new InvalidOperationException("The native link-plan value type is invalid."),
    };

    private static RuntimeLinkPlanAsset ResolveInput(
        string assetRoot,
        RuntimePackAsset asset) => new(
            assetRoot.TrimEnd('/') + "/" + asset.Path.Replace('\\', '/'),
            asset.Sha256);

    private static string MapPathArgument(
        string argument,
        Dictionary<string, string> paths)
    {
        if (paths.TryGetValue(argument, out var path))
        {
            return path;
        }

        const string allowedUndefinedPrefix = "--allow-undefined-file=";
        if (argument.StartsWith(allowedUndefinedPrefix, StringComparison.Ordinal) &&
            paths.TryGetValue(argument[allowedUndefinedPrefix.Length..], out path))
        {
            return allowedUndefinedPrefix + path;
        }

        return argument;
    }

    // One name for each file, so that an output is recognized as an input however the input was written.
    private static string WithSingleSeparators(string path) =>
        "/" + string.Join('/', path.Split('/', StringSplitOptions.RemoveEmptyEntries));

    private static void ValidateVirtualPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (path[0] != '/' || path.Contains('\\') ||
            path.Split('/').Any(part => part is "." or "..") ||
            path.EndsWith('/'))
        {
            throw new ArgumentException("Runtime link paths must be absolute Unix virtual file paths.", nameof(path));
        }
    }
}
