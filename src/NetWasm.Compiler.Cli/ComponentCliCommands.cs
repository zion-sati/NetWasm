// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Linq;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Cli;

internal sealed class ComponentizeCliCommand(
    IWitDocumentReader documents,
    IWitWorldValidator validator,
    IComponentManifestBuilder manifests,
    IComponentPackager packager,
    IComponentManifestInputReader manifestInputs,
    ITextFileWriter textFiles,
    IManagedInliningHintsParser inlineHints,
    IManagedEntryPointReader entryPoints,
    IWitWorldSelector worldSelector) : ICompilerCliCommand
{
    private readonly IWitDocumentReader _documents = documents ??
        throw new ArgumentNullException(nameof(documents));
    private readonly IWitWorldValidator _validator = validator ??
        throw new ArgumentNullException(nameof(validator));
    private readonly IComponentManifestBuilder _manifests = manifests ??
        throw new ArgumentNullException(nameof(manifests));
    private readonly IComponentPackager _packager = packager ??
        throw new ArgumentNullException(nameof(packager));
    private readonly IComponentManifestInputReader _manifestInputs = manifestInputs ??
        throw new ArgumentNullException(nameof(manifestInputs));
    private readonly ITextFileWriter _textFiles = textFiles ??
        throw new ArgumentNullException(nameof(textFiles));
    private readonly IManagedInliningHintsParser _inlineHints = inlineHints ??
        throw new ArgumentNullException(nameof(inlineHints));
    private readonly IManagedEntryPointReader _entryPoints = entryPoints ??
        throw new ArgumentNullException(nameof(entryPoints));
    private readonly IWitWorldSelector _worldSelector = worldSelector ??
        throw new ArgumentNullException(nameof(worldSelector));

    public string Name => ComponentizeCliOptions.CommandName;

    public FrozenSet<string> Options => ComponentizeCliOptions.Names;

    public int Run(NwcArguments arguments)
    {
        var options = ComponentizeCliOptions.Parse(arguments);
        var optimizationOverrides = _inlineHints.Parse(options.ManagedInliningHints);
        if (options.Converge)
            optimizationOverrides = (optimizationOverrides ?? new()) with { Converge = true };
        if (options.MergeSimilarFunctions is { } merge)
            optimizationOverrides = (optimizationOverrides ?? new()) with { MergeSimilarFunctions = merge };
        if (options.RelaxedSimd)
            optimizationOverrides = (optimizationOverrides ?? new()) with { RelaxedSimd = true };
        if (options.LowMemoryUnused is { } lowMemoryUnused)
            optimizationOverrides = (optimizationOverrides ?? new()) with { LowMemoryUnused = lowMemoryUnused };
        var target = options.Platform == WasmTarget.Wasm32
            ? ComponentTarget.Wasm32Wasi02
            : ComponentTarget.Wasm64Wasi02;
        var document = _documents.Read(options.Wit);
        var world = _worldSelector.SelectWorld(document, options.World);
        _validator.Validate(document, world);
        var manifest = options.PlainCoreModule
            ? null
            : _manifests.Build(
                document,
                world,
                target,
                _manifestInputs.Read(options));
        _packager.Package(new ComponentPackageRequest(
            options.CoreModule,
            options.Wit,
            options.World,
            options.Output,
            target,
            options.RuntimeModule,
            options.EntryAssembly is { } entryAssembly ? _entryPoints.Read(entryAssembly).Abi : null,
            Optimization: options.Optimization)
        {
            OptimizationOverrides = optimizationOverrides,
            PlainCoreModule = options.PlainCoreModule,
        });
        if (manifest is not null)
        {
            _textFiles.Write(options.Manifest!, JsonSerializer.Serialize(manifest, CliJsonContext.Default.ComponentManifest));
        }
        return 0;
    }
}

internal interface IComponentManifestInputReader
{
    ComponentManifestInputs Read(ComponentizeCliOptions options);
}

internal sealed class ComponentManifestInputReader : IComponentManifestInputReader
{
    private readonly ITextFileReader _textFiles;

    public ComponentManifestInputReader(ITextFileReader textFiles)
    {
        _textFiles = textFiles ?? throw new ArgumentNullException(nameof(textFiles));
    }

    public ComponentManifestInputs Read(ComponentizeCliOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var interop = options.InteropManifest is null
            ? null
            : JsonSerializer.Deserialize(
                _textFiles.Read(options.InteropManifest),
                CliReadJsonContext.Default.HostInteropManifest)
              ?? throw CliOptionException.Create(
                  $"interop manifest '{options.InteropManifest}' is empty");
        if (interop is not null)
        {
            var expectedTarget = options.Platform == WasmTarget.Wasm64
                ? "wasm64"
                : "wasm32";
            if (interop.Target != expectedTarget)
            {
                throw CliOptionException.Create(
                    $"interop manifest target '{interop.Target}' does not match component target '{expectedTarget}'");
            }
        }
        return new ComponentManifestInputs(
            interop is null
                ? ComponentJavaScriptBoundary.Empty
                : new ComponentJavaScriptBoundary(
                    [.. interop.Imports.Select(import => new ComponentJavaScriptImport(
                        import.Module,
                        import.Name,
                        import.Parameters,
                        import.Result,
                        import.AsyncReturn))],
                    [.. interop.Exports.Select(export => new ComponentJavaScriptExport(
                        export.Name,
                        export.Parameters,
                        export.Result,
                        export.AsyncReturn))]),
            new ComponentAdapterVersions(
                options.JcoVersion,
                options.Preview3ShimVersion))
        {
            ImportModules = interop is null || interop.ImportModules.IsDefault ? [] : interop.ImportModules,
        };
    }
}
