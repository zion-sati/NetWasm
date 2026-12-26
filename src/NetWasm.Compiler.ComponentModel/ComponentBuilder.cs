// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core.ManagedExecutables;

namespace NetWasm.Compiler.ComponentModel;

public interface IComponentBuilder
{
    ComponentManifest Build(ComponentBuildRequest request);
}

public sealed class ComponentBuilder(
    IWitDocumentReader documents,
    IWitWorldValidator worlds,
    IComponentImportModuleValidator imports,
    IComponentManifestBuilder manifests,
    IWitWorldSpecifierFormatter specifiers,
    IComponentPackager components,
    IWitWorldSelector worldSelector,
    ICommandExportValidator commandExports) : IComponentBuilder
{
    private readonly IWitDocumentReader _documents = documents ??
        throw new ArgumentNullException(nameof(documents));
    private readonly IWitWorldValidator _worlds = worlds ??
        throw new ArgumentNullException(nameof(worlds));
    private readonly IComponentImportModuleValidator _imports = imports ??
        throw new ArgumentNullException(nameof(imports));
    private readonly IComponentManifestBuilder _manifests = manifests ??
        throw new ArgumentNullException(nameof(manifests));
    private readonly IWitWorldSpecifierFormatter _specifiers = specifiers ??
        throw new ArgumentNullException(nameof(specifiers));
    private readonly IComponentPackager _components = components ??
        throw new ArgumentNullException(nameof(components));
    private readonly IWitWorldSelector _worldSelector = worldSelector ??
        throw new ArgumentNullException(nameof(worldSelector));
    private readonly ICommandExportValidator _commandExports = commandExports ??
        throw new ArgumentNullException(nameof(commandExports));

    public ComponentManifest Build(ComponentBuildRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var document = _documents.Read(request.WitPath);
        var world = _worldSelector.SelectWorld(document, request.World);
        _worlds.Validate(document, world);
        _imports.Validate(request);
        _commandExports.Validate(request, document, world);
        var manifest = _manifests.Build(
            document,
            world,
            request.Target,
            request.ManifestInputs);
        _components.Package(new(
            request.CoreModulePath,
            request.WitPath,
            _specifiers.Format(world),
            request.OutputPath,
            request.Target,
            request.RuntimeModulePath,
            request.ManagedExecutableEntryPoint,
            request.Optimization,
            request.StructuredDiagnostics)
        {
            OptimizationOverrides = request.OptimizationOverrides,
            PlainCoreModule = request.PlainCoreModule,
            DebugInformation = request.DebugInformation,
        });
        return manifest;
    }
}
