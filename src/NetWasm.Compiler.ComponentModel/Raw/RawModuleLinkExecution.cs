// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.Snapshots;

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IRawModuleLinkExecution
{
    void Run(RawModuleLinkRequest request, ComponentPackageWorkspace workspace);
}

public sealed class RawModuleLinkExecution(
    IEmscriptenEnvironmentShimWriter environment,
    IComponentCoreModuleMergeRunner merge,
    IStartupSnapshotEvaluator snapshots,
    IComponentCoreModuleOptimizer optimizer,
    IFileMover files,
    IWasmOptimizationSettingsResolver optimizationSettings,
    IModuleInterfaceSectionWriter interfaces,
    IModuleBuildSectionWriter builds) : IRawModuleLinkExecution
{
    private readonly IEmscriptenEnvironmentShimWriter _environment = environment ??
        throw new ArgumentNullException(nameof(environment));
    private readonly IComponentCoreModuleMergeRunner _merge = merge ??
        throw new ArgumentNullException(nameof(merge));
    private readonly IStartupSnapshotEvaluator _snapshots = snapshots ??
        throw new ArgumentNullException(nameof(snapshots));
    private readonly IComponentCoreModuleOptimizer _optimizer = optimizer ??
        throw new ArgumentNullException(nameof(optimizer));
    private readonly IFileMover _files = files ??
        throw new ArgumentNullException(nameof(files));
    private readonly IWasmOptimizationSettingsResolver _optimizationSettings = optimizationSettings ??
        throw new ArgumentNullException(nameof(optimizationSettings));
    private readonly IModuleInterfaceSectionWriter _interfaces = interfaces ??
        throw new ArgumentNullException(nameof(interfaces));
    private readonly IModuleBuildSectionWriter _builds = builds ??
        throw new ArgumentNullException(nameof(builds));

    public void Run(RawModuleLinkRequest request, ComponentPackageWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(workspace);
        if (request.InternalRuntimeExports.IsDefault ||
            request.InternalApplicationExports.IsDefault)
            throw ComponentException.Invalid("raw module internal exports are uninitialized");
        if (request.Pieces.IsDefault)
            throw ComponentException.Invalid("raw module lazily loaded pieces are uninitialized");
        try
        {
            var settings = _optimizationSettings.Resolve(request.Optimization, request.OptimizationOverrides);
            var environment = Path.Combine(workspace.TemporaryDirectory, "environment.wasm");
            var merged = Path.Combine(workspace.TemporaryDirectory, "merged.wasm");
            var sanitized = Path.Combine(workspace.TemporaryDirectory, "sanitized.wasm");
            var sanitizedRuntime = Path.Combine(
                workspace.TemporaryDirectory,
                "runtime-sanitized.wasm");
            _environment.Write(environment, request.Target);
            // The internal exports only link the runtime and the application, so the merged
            // module drops them, and the optimizer can remove what only they reached.
            var removedExports = request.InternalRuntimeExports
                .AddRange(request.InternalApplicationExports);
            var optimizerInput = removedExports.IsEmpty ? merged : sanitized;
            _merge.Run(new ComponentCoreModuleMergeRequest(
                request.ApplicationModulePath,
                request.RuntimeModulePath,
                environment,
                optimizerInput,
                request.Target)
            {
                ApplicationInlineAnnotations = settings.ManagedInlineAnnotations,
                RuntimeInlineAnnotations = settings.RuntimeInlineAnnotations,
                Exports = removedExports.IsEmpty ? null : new(null, removedExports),
                Intermediates = new(sanitized, sanitizedRuntime, merged),
                KeepNames = DiagnosticNames.KeptWith(request.DebugInformation is not null),
                RelaxedSimd = settings.RelaxedSimd,
                KeepComponentTypes = false,
            });
            _snapshots.Evaluate(
                optimizerInput, request.Target, DiagnosticNames.KeptWith(request.DebugInformation is not null),
                settings.RelaxedSimd);
            _optimizer.Optimize(
                optimizerInput,
                workspace.LinkedModulePath,
                request.Target,
                settings.BackendPreset,
                settings.Converge,
                settings.LowMemoryUnused,
                request.DebugInformation is not null,
                settings.MergeSimilarFunctions,
                settings.LoopBranchLayout,
                settings.CommutativeOperandOrder,
                settings.LoopValueHolding,
                settings.RelaxedSimd);
            if (request.HostInterface is { } host) _interfaces.Write(workspace.LinkedModulePath, host);
            var pieces = request.Pieces
                .Select((_, index) => Path.Combine(workspace.TemporaryDirectory, $"piece-{index}.wasm"))
                .ToImmutableArray();
            for (var index = 0; index < pieces.Length; index++)
            {
                _optimizer.Optimize(
                    request.Pieces[index].ModulePath,
                    pieces[index],
                    request.Target,
                    settings.BackendPreset,
                    settings.Converge,
                    settings.LowMemoryUnused,
                    request.DebugInformation is not null,
                    settings.MergeSimilarFunctions,
                    settings.LoopBranchLayout,
                    settings.CommutativeOperandOrder,
                    settings.LoopValueHolding,
                    settings.RelaxedSimd);
            }
            if (request.HostInterface is not null && !pieces.IsEmpty) _builds.Write(workspace.LinkedModulePath, pieces);
            _files.Move(workspace.LinkedModulePath, request.OutputPath);
            for (var index = 0; index < pieces.Length; index++) _files.Move(pieces[index], request.Pieces[index].OutputPath);
        }
        finally
        {
            workspace.Dispose();
        }
    }
}
