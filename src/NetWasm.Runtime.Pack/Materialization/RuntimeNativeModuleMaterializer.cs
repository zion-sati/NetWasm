// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NetWasm.Runtime.Pack.Planning;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed class RuntimeNativeModuleMaterializer(
    IRuntimeNativeLibraryResolver libraries,
    IRuntimeNativeProviderSelector providers,
    IRuntimeMemoryPlanBuilder memoryPlans,
    IRuntimeNativeArchiveValidationArgumentBuilder archiveArguments,
    IRuntimeLinkArgumentBuilder linkArguments,
    IRuntimeOptimizationArgumentBuilder optimizationArguments,
    ILinkedRuntimeModuleReader modules,
    ILinkedMemoryLayoutCalculator linkedLayouts,
    ILinkedMemoryLayoutValidator layoutValidator,
    ILinkerSymbolTraceReader traces,
    IRuntimeNativeBindingValidator bindingValidator,
    IRuntimeMaterializationCacheKeyBuilder cacheKeys,
    IRuntimeMaterializationCacheReader cacheReader,
    IRuntimeMaterializationCacheWriter cacheWriter,
    IRuntimeArtifactPublisher publisher,
    IRuntimeArtifactWriter artifactWriter,
    IRuntimeInlineIntentWriter inlineIntents,
    IRuntimeArtifactReader artifacts,
    IRuntimeNativeArchiveSnapshotter snapshots,
    ICommandInvoker commands,
    IRuntimeNativeLinkWorkspaceFactory workspaces,
    IRuntimeLinkExportPlanBuilder exports,
    IRuntimeLinkedImportValidator imports,
    IRuntimeNativeModuleValidator validation,
    IRuntimeNativeValidationProfileValidator profiles,
    IRuntimeNativeArchiveFeatureValidator archiveFeatures,
    ILinkerCommandFactory linkerCommands,
    IRuntimeExceptionHandlingTranslator exceptionHandling,
    IRuntimeEnvImportRelocator envImportRelocator,
    IRuntimeIndirectCallRedirector indirectCalls,
    IRuntimeUndefinedSymbolReporter undefinedSymbols) : IRuntimeNativeModuleMaterializer
{
    public RuntimeMaterialization Materialize(RuntimeNativeMaterializationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Consumer);
        // The global base alignment only spares a relink. A native link whose initial memory it
        // pushes past the maximum is linked again without it, as a build without it would be.
        try
        {
            return MaterializeLinked(request);
        }
        catch (RuntimeMemoryLimitException) when (request.Consumer.GlobalBaseAlignmentBytes != 0)
        {
            return MaterializeLinked(request with { Consumer = request.Consumer with { GlobalBaseAlignmentBytes = 0 } });
        }
    }

    private RuntimeMaterialization MaterializeLinked(RuntimeNativeMaterializationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request.Manifest);
        ArgumentNullException.ThrowIfNull(request.Target);
        ArgumentNullException.ThrowIfNull(request.SourceLayout);
        var callbackSupport = request.SourceLayout.NativeCallbackSupport;
        var importModules = request.SourceLayout.ImportModules.IsDefault
            ? null
            : request.SourceLayout.ImportModules.ToHashSet(StringComparer.Ordinal);
        if (request.SourceLayout.NativeImports.IsDefault ||
            request.SourceLayout.NativeImports.IsEmpty && callbackSupport is null ||
            request.SystemLibraryPaths.IsDefault ||
            request.SourceLayout.Target != request.Consumer.Target || request.Target.Target != request.Consumer.Target)
            throw new InvalidOperationException(
                "Native materialization requires reached native imports or callback support and runtime library paths.");
        var profile = request.Target.NativeValidation ??
            throw new InvalidOperationException("Static native calls require a runtime pack with an explicit native validation profile.");
        profiles.Validate(profile, request.Consumer.Target);
        if (request.Consumer.PlainCoreModule)
        {
            profile = profile.WithoutWasi();
        }
        var started = Stopwatch.GetTimestamp();
        var consumer = request.Consumer;
        var runtimeAllowedPath = Path.GetFullPath(Path.Combine(
            consumer.AssetRoot,
            request.Target.AllowedUndefinedSymbols.Path));
        var envImports = consumer.EnvImports.IsDefaultOrEmpty
            ? []
            : RuntimeEnvImportRules.Validate(consumer.EnvImports, consumer.RawWasmOutput, importModules,
                Encoding.UTF8.GetString(artifacts.Read(runtimeAllowedPath))
                    .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .ToHashSet(StringComparer.Ordinal));
        // NetWasm's stand-ins define Emscripten's GL functions weakly and would replace any the project's JavaScript
        // supplies, so a raw output that declares one of them supplies them all; any other output links the stand-ins.
        var scriptSuppliesEmscripten = consumer.RawWasmOutput && !envImports.IsEmpty &&
            request.Target.EmscriptenArchives is { } emscripten &&
            RuntimeArchiveSymbolTable.Parse(artifacts.Read(Path.GetFullPath(Path.Combine(
                    consumer.AssetRoot, emscripten.StandIns.Path))))
                .Overlaps(envImports.Select(import => import.Name));
        var callbackObject = ReadCallbackObject(
            callbackSupport,
            consumer.NativeCallbackObjectPath,
            artifacts);
        var plan = memoryPlans.Build(new(request.Target, request.Manifest.WasmPageSize,
            request.SourceLayout.ApplicationStaticDataEnd, consumer.InitialHeapSizeBytes, consumer.MaximumMemorySizeBytes)
        { GlobalBaseAlignmentBytes = consumer.GlobalBaseAlignmentBytes });
        var bindings = ImmutableArray<RuntimeNativeBinding>.Empty;
        if (!request.SourceLayout.NativeImports.IsEmpty)
        {
            var resolved = libraries.Resolve(new(
                consumer.Target,
                request.SourceLayout.NativeImports,
                consumer.NativeLibraries));
            bindings = providers.Select(new(
                consumer.Target,
                request.SourceLayout.NativeImports,
                resolved));
        }
        var exportRequest = new RuntimeLinkExportPlanRequest(
            request.Manifest.Exports,
            bindings)
        {
            RuntimeFeatures = request.SourceLayout.RuntimeFeatures,
            NativeCallbackSupport = callbackSupport,
            SystemExports = request.SystemExports,
            JavaScriptHost = consumer.RunsOnJavaScriptHost,
        };
        var internalExports = exports.Build(exportRequest).InternalExports;
        var identityCallbackAllowPath = callbackSupport is null
            ? null
            : Path.GetFullPath(consumer.NativeCallbackObjectPath!) + ".allow-undefined";
        var identityLink = new RuntimeLinkRequest(request.Manifest, request.Target,
            new(plan.RuntimeGlobalBase, null, plan.MaximumMemorySizeBytes), consumer.AssetRoot,
            request.SystemLibraryPaths, consumer.OutputPath)
        {
            RuntimeFeatures = request.SourceLayout.RuntimeFeatures,
            NativeBindings = bindings,
            NativeCallbackObjectPath = callbackSupport is null
                ? null
                : consumer.NativeCallbackObjectPath,
            NativeCallbackAllowedUndefinedPath = identityCallbackAllowPath,
            NativeCallbackSupport = callbackSupport,
            SystemExports = request.SystemExports,
            PlainCoreModule = consumer.PlainCoreModule,
            ScriptSuppliesEmscriptenFunctions = scriptSuppliesEmscripten,
        };
        var identityArguments = linkArguments.Build(identityLink);
        var identityOptimization = optimizationArguments.Build(new(
            request.Target,
            consumer.OutputPath,
            consumer.Optimization)
        {
            RuntimeGlobalBase = plan.RuntimeGlobalBase,
        });
        var keyRequest = new RuntimeNativeMaterializationCacheKeyRequest(consumer.BuildIdentity, request.Manifest,
            request.Target, plan, bindings, consumer.Optimization, identityArguments, identityOptimization,
            consumer.AssetRoot, consumer.OutputPath)
        {
            EnvImports = envImports,
            NativeCallbackSupport = callbackSupport,
            NativeCallbackObjectPath = identityLink.NativeCallbackObjectPath,
            NativeCallbackAllowedUndefinedPath =
                identityLink.NativeCallbackAllowedUndefinedPath,
        };
        var key = cacheKeys.Build(keyRequest);
        var slot = new RuntimeMaterializationCacheSlot(consumer.Target, consumer.Optimization);
        var lookupStarted = Stopwatch.GetTimestamp();
        var cached = cacheReader.Read(consumer.CacheDirectory, slot, key);
        var lookupMilliseconds = Stopwatch.GetElapsedTime(lookupStarted).TotalMilliseconds;
        if (cached.Outcome == RuntimeMaterializationCacheOutcome.Hit)
        {
            try
            {
                if (cached.NativeEvidence is null || cached.NativeEvidence.Layout is null ||
                    cached.NativeEvidence.Bindings.IsDefault || cached.NativeEvidence.Bindings.Any(binding => binding is null) ||
                    cached.Bytes is null || cached.Sha256 is null)
                    throw new InvalidOperationException("The native cache entry lacks linked evidence.");
                var module = modules.Read(cached.Bytes);
                imports.Validate(profile, module, callbackSupport, importModules);
                layoutValidator.Validate(plan, module.MemoryLayout, cached.NativeEvidence.Layout);
                var expected = linkedLayouts.Calculate(plan, module.MemoryLayout);
                layoutValidator.Validate(plan, module.MemoryLayout, expected);
                bindingValidator.Validate(new RuntimeNativeCachedBindingValidationRequest(bindings, cached.NativeEvidence.Bindings, module));
            }
            catch (InvalidOperationException)
            {
                cached = new(RuntimeMaterializationCacheOutcome.Corrupt, null, null);
            }
            if (cached.Outcome == RuntimeMaterializationCacheOutcome.Hit)
            {
                using var warmWorkspace = workspaces.Create(consumer.LogDirectory);
                var warmOutput = Path.Combine(warmWorkspace.DirectoryPath, "cached-runtime.wasm");
                artifactWriter.Write(warmOutput, cached.Bytes!);
                validation.Validate(new(profile, consumer.Target, warmOutput, consumer.WasmToolsNodePath,
                    consumer.WasmToolsCommandPath, consumer.WasmToolsModulePath,
                    Path.Combine(warmWorkspace.LogDirectoryPath, "native-cache-validate.log"))
                {
                    NativeWasmToolsPath = consumer.NativeWasmToolsPath,
                });
                publisher.PublishIfDifferent(consumer.OutputPath, cached.Bytes!, cached.Sha256!);
                return Result(request, cached.NativeEvidence!.Layout, cached.Sha256!, key, cached.Outcome,
                    false, cached.Bytes!.LongLength, lookupMilliseconds, started, internalExports);
            }
        }

        // Link into an owned workspace. Only the fully validated bytes are published.
        using var workspace = workspaces.Create(consumer.LogDirectory);
        var output = Path.Combine(workspace.DirectoryPath, "runtime.wasm");
        string? ownedCallbackPath = null;
        string? ownedAllowPath = null;
        if (callbackSupport is not null)
        {
            ownedCallbackPath = Path.Combine(
                workspace.DirectoryPath,
                callbackSupport.FileName);
            artifactWriter.Write(
                ownedCallbackPath,
                callbackObject!);
        }
        // The runtime's own undefined functions, plus the callbacks' and the declared env functions.
        if (callbackSupport is not null || !envImports.IsEmpty)
        {
            ownedAllowPath = Path.Combine(
                workspace.DirectoryPath,
                "combined.allow-undefined");
            var allowed = CombineAllowedUndefinedSymbols(
                artifacts.Read(runtimeAllowedPath),
                (callbackSupport?.Callbacks.Select(callback => callback.RuntimeImportSymbol) ?? [])
                    .Concat(envImports.Select(import => import.Name)));
            artifactWriter.Write(
                ownedAllowPath,
                allowed);
        }
        var selectedArchives = bindings.Select(binding => binding.Provider)
            .DistinctBy(provider => provider.Path, StringComparer.Ordinal).ToImmutableArray();
        var ownedArchives = selectedArchives.IsEmpty
            ? []
            : snapshots.Snapshot(new(selectedArchives, workspace.DirectoryPath));
        var ownedByPath = ownedArchives.ToDictionary(archive => archive.Provider.Path, StringComparer.Ordinal);
        var ownedBindings = bindings.Select(binding => binding with
        {
            Provider = binding.Provider with { Path = ownedByPath[binding.Provider.Path].SnapshotPath },
        }).ToImmutableArray();
        var legacyExceptions = false;
        var cxxExceptions = false;
        for (var index = 0; index < ownedArchives.Length; index++)
        {
            var provider = ownedArchives[index];
            var members = Path.Combine(workspace.DirectoryPath, $"archive-{index}.o");
            commands.Invoke(linkerCommands.Create(consumer.WasmLdPath,
                archiveArguments.Build(new(consumer.Target, provider.SnapshotPath, members)),
                Path.Combine(workspace.LogDirectoryPath, $"native-archive-validation-{index}.log")));
            var features = archiveFeatures.Validate(new(provider.Provider.LibraryName, new(profile, consumer.Target, members,
                consumer.WasmToolsNodePath, consumer.WasmToolsCommandPath, consumer.WasmToolsModulePath,
                Path.Combine(workspace.LogDirectoryPath, $"native-archive-features-{index}.log"))
            {
                NativeWasmToolsPath = consumer.NativeWasmToolsPath,
            }));
            legacyExceptions |= features.UsesLegacyExceptions;
            cxxExceptions |= features.UsesCxxExceptions;
        }
        // A link that leaves functions undefined names them; the declared env functions move to the project's modules.
        void Link(RuntimeLinkRequest linkRequest, string log)
        {
            try
            {
                commands.Invoke(linkerCommands.Create(consumer.WasmLdPath, linkArguments.Build(linkRequest), log));
            }
            catch (InvalidOperationException exception)
            {
                throw undefinedSymbols.Explain(Encoding.UTF8.GetString(artifacts.Read(log)), consumer.RawWasmOutput,
                    exception) ?? exception;
            }
            if (!envImports.IsEmpty)
                artifactWriter.Write(output, envImportRelocator.Relocate(artifacts.Read(output), envImports));
            if (callbackSupport is { AskingTrampolines.IsEmpty: false })
                artifactWriter.Write(output, indirectCalls.Redirect(artifacts.Read(output), callbackSupport.AskingTrampolines));
        }
        var link = identityLink with
        {
            SystemLibraryPaths = RuntimeExceptionSystemLibraries.Select(
                request.SystemLibraryPaths, request.ExceptionSystemLibraryPaths, cxxExceptions),
            OutputPath = output,
            NativeBindings = ownedBindings,
            NativeCallbackObjectPath = ownedCallbackPath,
            NativeCallbackAllowedUndefinedPath = callbackSupport is null ? null : ownedAllowPath,
            AllowedUndefinedPath = callbackSupport is null ? ownedAllowPath : null,
        };
        var generated = ImmutableArray.Create(output + ".lto.o");
        var probeLog = Path.Combine(workspace.LogDirectoryPath, "native-probe-link.log");
        Link(link, probeLog);
        var probe = modules.Read(artifacts.Read(output));
        imports.Validate(profile, probe, callbackSupport, importModules);
        bindingValidator.Validate(new RuntimeNativeBindingValidationRequest(ownedBindings, generated,
            traces.Read(Encoding.UTF8.GetString(artifacts.Read(probeLog))), probe));
        var finalLayout = linkedLayouts.Calculate(plan, probe.MemoryLayout);
        link = link with { Layout = link.Layout with { InitialMemorySizeBytes = finalLayout.InitialMemorySizeBytes } };
        var finalLog = Path.Combine(workspace.LogDirectoryPath, "native-final-link.log");
        Link(link, finalLog);
        var finalTrace = traces.Read(Encoding.UTF8.GetString(artifacts.Read(finalLog)));
        var linked = modules.Read(artifacts.Read(output));
        imports.Validate(profile, linked, callbackSupport, importModules);
        layoutValidator.Validate(plan, linked.MemoryLayout, finalLayout);
        bindingValidator.Validate(new RuntimeNativeBindingValidationRequest(ownedBindings, generated, finalTrace, linked));
        if (legacyExceptions)
            exceptionHandling.Translate(new(consumer.WasmOptPath, output, profile.Features,
                Path.Combine(workspace.LogDirectoryPath, "native-exnref.log"))
            {
                MaximumThreads = consumer.MaximumThreads,
            });
        if (consumer.Optimization != RuntimeWasmOptimization.None)
            commands.Invoke(new(consumer.WasmOptPath,
                optimizationArguments.Build(new(request.Target, output, consumer.Optimization)
                {
                    RuntimeGlobalBase = plan.RuntimeGlobalBase,
                }),
                Path.Combine(workspace.LogDirectoryPath, "native-optimize.log"))
            {
                MaximumThreads = consumer.MaximumThreads,
            });
        var annotated = inlineIntents.Write(
            artifacts.Read(output), request.Manifest.InlineIntents);
        artifactWriter.Write(output, annotated);
        validation.Validate(new(profile, consumer.Target, output, consumer.WasmToolsNodePath,
            consumer.WasmToolsCommandPath, consumer.WasmToolsModulePath,
            Path.Combine(workspace.LogDirectoryPath, "native-validate.log"))
        {
            NativeWasmToolsPath = consumer.NativeWasmToolsPath,
        });
        var bytes = artifacts.Read(output);
        var optimized = modules.Read(bytes);
        imports.Validate(profile, optimized, callbackSupport, importModules);
        layoutValidator.Validate(plan, optimized.MemoryLayout, finalLayout);
        var validated = bindingValidator.Validate(new RuntimeNativeBindingValidationRequest(ownedBindings, generated, finalTrace, optimized));
        var digest = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        // Provenance was observed against verified snapshots. Persist the stable
        // provider identity, not an invocation-local path that is about to vanish.
        var evidence = new RuntimeNativeCacheEvidence(finalLayout, validated.Select((binding, index) =>
            binding with { ProviderPath = bindings[index].Provider.Path }).ToImmutableArray());
        try
        {
            cacheWriter.Write(consumer.CacheDirectory, slot, key, bytes, digest, evidence);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Optional cache storage cannot invalidate the fully validated artifact.
        }
        publisher.PublishIfDifferent(consumer.OutputPath, bytes, digest);
        return Result(request, finalLayout, digest, key, cached.Outcome, true, bytes.LongLength, lookupMilliseconds, started, internalExports);
    }

    private static byte[]? ReadCallbackObject(
        RuntimeNativeCallbackSupport? support,
        string? path,
        IRuntimeArtifactReader artifacts)
    {
        if (support is null)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                throw new InvalidOperationException(
                    "The compiler callback support object has no runtime layout authority.");
            }
            return null;
        }
        if (string.IsNullOrWhiteSpace(path) ||
            !string.Equals(Path.GetFileName(path), support.FileName,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The compiler callback support object identity is invalid.");
        }
        var bytes = artifacts.Read(path);
        var digest = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(digest, support.Sha256, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The compiler callback support object digest is invalid.");
        }
        return bytes;
    }

    private static byte[] CombineAllowedUndefinedSymbols(
        byte[] runtimeSymbols,
        IEnumerable<string> callbackSymbols)
    {
        ArgumentNullException.ThrowIfNull(runtimeSymbols);
        ArgumentNullException.ThrowIfNull(callbackSymbols);
        using var combined = new MemoryStream();
        combined.Write(runtimeSymbols);
        if (runtimeSymbols.Length > 0 && runtimeSymbols[^1] != (byte)'\n')
            combined.WriteByte((byte)'\n');
        var callbacks = Encoding.UTF8.GetBytes(
            string.Join('\n', callbackSymbols) + "\n");
        combined.Write(callbacks);
        return combined.ToArray();
    }

    private static RuntimeMaterialization Result(RuntimeNativeMaterializationRequest request, RuntimeLinkedMemoryLayout layout,
        string digest, RuntimeMaterializationCacheKey key, RuntimeMaterializationCacheOutcome outcome,
        bool recomputed, long bytes, double lookupMilliseconds, long started, ImmutableArray<RuntimeLinkExport> internalExports) =>
        new(request.Target.Target, Path.GetFullPath(request.Consumer.OutputPath), digest, request.Manifest.RuntimeAbi,
            request.Manifest.Provenance.BuildSeam, request.Manifest.Provenance.ToolchainFingerprint,
            layout.RuntimeGlobalBase, layout.HeapBase, layout.InitialMemorySizeBytes, layout.MaximumMemorySizeBytes,
            new("runtime-materialization", key.Prefix, outcome, recomputed, bytes, lookupMilliseconds,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds))
        {
            GarbageCollector = request.Target.GarbageCollector,
            InternalRuntimeExports = internalExports,
            InternalApplicationExports = request.SourceLayout.NativeCallbackSupport is null
                ? []
                : [.. request.SourceLayout.NativeCallbackSupport
                    .TemporaryApplicationExports.Select(name =>
                        new RuntimeLinkExport(name, 0))],
        };
}
