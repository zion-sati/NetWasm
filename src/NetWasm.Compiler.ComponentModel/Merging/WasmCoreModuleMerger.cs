// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System;
using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>A core module to merge, under the name the other inputs import its exports by.</summary>
public sealed record WasmMergeInput(string Name, byte[] Module)
{
    // Which of the module's function-level inline hints the merged module keeps.
    public WasmInlineAnnotationSelection InlineAnnotations { get; init; } = WasmInlineAnnotationSelection.Preserve;

    // Whether the module's exports only answer the other inputs' imports, so the merged module has none of them.
    public bool HasInternalExports { get; init; }

    // The export that runs when the merged module starts, for a module without a start function of its own.
    public string? StartExport { get; init; }

    // The function imports another input answers under a name of its own; null when each import names its provider.
    public WasmImportRedirection? Redirection { get; init; }
}

// The functions of these names, imported from From, come from the input named To.
public sealed record WasmImportRedirection(string From, ImmutableHashSet<string> Names, string To);

public interface IWasmCoreModuleMerger
{
    // One module holding every input: each import that names another input's export becomes
    // that export's entity; every other import, and every definition, is kept, and every export
    // the selection keeps (all of them without one). With keepNames, the inputs' function names
    // name the merged functions, as wasm-merge -g keeps them.
    byte[] Merge(IReadOnlyList<WasmMergeInput> inputs, WasmExportSelection? exports = null, bool keepNames = false);
}

/// <summary>
/// Merges NetWasm's core modules as wasm-merge did, without reading them into an IR: the
/// application's code is copied with only its moved indices rewritten, so a merge costs about
/// a copy of the module. Like wasm-merge, it optimizes nothing: identical function types become
/// one, and unused definitions stay for the optimizer to remove at O1 and above.
/// </summary>
public sealed class WasmCoreModuleMerger : IWasmCoreModuleMerger
{
    public byte[] Merge(IReadOnlyList<WasmMergeInput> inputs, WasmExportSelection? exports = null, bool keepNames = false)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Count == 0) throw new ArgumentException("A merge needs at least one module.", nameof(inputs));
        var filter = exports is null ? null : new WasmExportFilter(exports);
        var names = new Dictionary<string, int>(StringComparer.Ordinal);
        var modules = new WasmMergeModule[inputs.Count];
        for (var index = 0; index < inputs.Count; index++)
        {
            var input = inputs[index] ?? throw new ArgumentException("A merge input is missing.", nameof(inputs));
            if (!names.TryAdd(input.Name, index))
                throw WasmMergeRead.Invalid($"two modules to merge are both named '{input.Name}'");
            modules[index] = WasmMergeModule.Parse(input);
            if (modules[index].UsesTypedReferences) throw WasmMergeRead.TypedReferences();
        }
        return new WasmMergeWriter(WasmMergePlanner.Plan(modules, names), filter, keepNames).Write();
    }
}

/// <summary>Links NetWasm's runtime, application and support modules into one core module.</summary>
public sealed class WasmCoreModuleMergeRunner(
    IByteFileReader reader,
    IByteFileWriter writer,
    IWasmCoreModuleMerger merger) : IComponentCoreModuleMergeRunner
{
    private readonly IByteFileReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IByteFileWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IWasmCoreModuleMerger _merger = merger ?? throw new ArgumentNullException(nameof(merger));

    public void Run(ComponentCoreModuleMergeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var runtime = _reader.Read(request.RuntimeModulePath);
        if (!request.KeepComponentTypes)
        {
            runtime = WasmCustomSections.Replace(
                runtime, static name => name.StartsWith("component-type:", StringComparison.Ordinal), []);
        }
        var inputs = new List<WasmMergeInput>
        {
            new(RuntimeAbi.RuntimeModule, runtime)
            {
                InlineAnnotations = request.RuntimeInlineAnnotations,
            },
            new(RuntimeAbi.ApplicationModule, _reader.Read(request.ApplicationModulePath))
            {
                InlineAnnotations = request.ApplicationInlineAnnotations,
            },
            new("env", _reader.Read(request.EnvironmentModulePath)),
        };
        if (request.HostModulePath is not null)
            inputs.Add(new(RuntimeAbi.HostModule, _reader.Read(request.HostModulePath)));
        if (request.ManagedExecutableAdapterModulePath is not null)
            inputs.Add(new("netwasm.command.v1", _reader.Read(request.ManagedExecutableAdapterModulePath)));
        // One pass selects the hints and the exports as it merges; no intermediate module is written.
        _writer.Write(request.OutputPath, _merger.Merge(inputs, request.Exports, request.KeepNames));
    }
}
