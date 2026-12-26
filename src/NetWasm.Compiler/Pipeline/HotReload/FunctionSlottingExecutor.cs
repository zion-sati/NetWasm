// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

// Gives a hot-reload build's module its function table, once the compile is over: the module kept for the next compile,
// which the early cutoff patches, calls its functions directly. A served compile gets its patch here too.
internal sealed class FunctionSlottingExecutor(ICompilationPipelineExecutor executor, IFunctionSlotWriter slots,
    IPatchBuilder patches, IHotReloadBuildWriter builds) : ICompilationPipelineExecutor
{
    private readonly ICompilationPipelineExecutor _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    private readonly IFunctionSlotWriter _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IPatchBuilder _patches = patches ?? throw new ArgumentNullException(nameof(patches));
    private readonly IHotReloadBuildWriter _builds = builds ?? throw new ArgumentNullException(nameof(builds));

    public CompilationOutcome Execute(CompilerOptions options, bool serveFromLastCompile = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        var outcome = _executor.Execute(options, serveFromLastCompile);
        if (options.HotReloadAssemblies.IsEmpty) return outcome;
        var build = new HotReloadBuild(Path.GetFileNameWithoutExtension(options.EntryAssemblyPath),
            HotReloadBuild.Identify(outcome.Module.ApplicationModule));
        var module = _builds.Write(
            _slots.Write(new(outcome.Module.ApplicationModule, outcome.Module.SlottedFunctions, PatchReserve.HotReload.Functions)), build);
        byte[]? patch = null;
        if (_patches.Build(outcome.Module) is { } written)
        {
            build = build with { From = outcome.Module.PatchContent!.From };
            patch = _builds.Write(written, build);
        }
        return new(
            outcome.Full is { } full ? full with { ApplicationModule = module } : null,
            outcome.Module with
            {
                ApplicationModule = module,
                Patch = patch,
                HotReloadBuild = build,
                RestartReason = patch is null && outcome.Module.PatchContent is not null
                    ? "the edit changes a function that the running app calls directly"
                    : outcome.Module.RestartReason,
            });
    }
}
