// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core.ManagedExecutables;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class ComponentBuilderTests
{
    [Fact]
    public void BuildsManifestAndPackagesSelectedWorldThroughTheCapability()
    {
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11", [], []);
        var document = new WitDocument([], [], [world], [], "{}");
        var documents = new RecordingDocumentReader(document);
        var worlds = new RecordingWorldValidator();
        var manifests = new RecordingManifestBuilder();
        var components = new RecordingPackager();
        var builder = AsBuilder(new ComponentBuilder(
            documents,
            worlds,
            new RecordingImportValidator(),
            manifests,
            new WitWorldSpecifierFormatter(),
            components, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));
        var request = new ComponentBuildRequest(
            "application.wasm",
            "runtime.wasm",
            "command.wit",
            "command",
            "application.component.wasm",
            ComponentTarget.Wasm32Wasi02,
            new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None))
        { OptimizationOverrides = new(ManagedInliningHints.Preserve) };

        var result = builder.Build(request);

        Assert.Same(manifests.Manifest, result);
        Assert.Equal("command.wit", documents.Path);
        Assert.Same(document, worlds.Document);
        Assert.Same(world, worlds.World);
        Assert.Same(document, manifests.Document);
        Assert.Same(world, manifests.World);
        Assert.Equal(request.Target, manifests.Target);
        Assert.Equal(request.ManifestInputs, manifests.Inputs);
        Assert.Equal(request.CoreModulePath, components.Request!.CoreModulePath);
        Assert.Equal(request.RuntimeModulePath, components.Request.RuntimeModulePath);
        Assert.Equal("wasi:cli/command@0.2.11", components.Request.World);
        Assert.Equal(request.OutputPath, components.Request.OutputPath);
        Assert.Same(request.OptimizationOverrides, components.Request.OptimizationOverrides);
    }

    // An asynchronous Main is a callback-lifted wasi:cli/run in every world, so the entry point
    // links as the compiler recorded it.
    [Theory]
    [InlineData("run", "wasi:cli@0.3.2", ManagedExecutableCompletionShape.Asynchronous)]
    [InlineData("run", "wasi:cli@0.3.2", ManagedExecutableCompletionShape.Synchronous)]
    [InlineData("command", "netwasm:diagnostics@1.0.0", ManagedExecutableCompletionShape.Asynchronous)]
    public void LinksTheEntryPointAsTheCompilerRecordedIt(
        string exportedInterface,
        string package,
        ManagedExecutableCompletionShape selected)
    {
        var exported = new WitInterface(0, exportedInterface, package, ImmutableDictionary<string, int>.Empty, []);
        var world = new WitWorld(0, "command", "netwasm:component@1.0.0", [], [new(exportedInterface, 0, null)]);
        var components = new RecordingPackager();
        var builder = AsBuilder(new ComponentBuilder(
            new RecordingDocumentReader(new WitDocument([], [exported], [world], [], "{}")),
            new RecordingWorldValidator(),
            new RecordingImportValidator(),
            new RecordingManifestBuilder(),
            new WitWorldSpecifierFormatter(),
            components, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));
        var entryPoint = new ManagedExecutableEntryPointAbi(
            ManagedExecutableParameterShape.StringArray,
            ManagedExecutableReturnShape.ExitCode,
            selected);

        builder.Build(new ComponentBuildRequest(
            "application.wasm",
            "runtime.wasm",
            "command.wit",
            "command",
            "application.component.wasm",
            ComponentTarget.Wasm32Wasi02,
            new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None),
            entryPoint));

        Assert.Equal(entryPoint, components.Request!.ManagedExecutableEntryPoint);
    }

    [Fact]
    public void LeavesALibraryWithoutAnEntryPoint()
    {
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11", [], []);
        var components = new RecordingPackager();
        AsBuilder(new ComponentBuilder(
            new RecordingDocumentReader(new WitDocument([], [], [world], [], "{}")),
            new RecordingWorldValidator(),
            new RecordingImportValidator(),
            new RecordingManifestBuilder(),
            new WitWorldSpecifierFormatter(),
            components, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports())).Build(new ComponentBuildRequest(
            "application.wasm",
            "runtime.wasm",
            "command.wit",
            "command",
            "application.component.wasm",
            ComponentTarget.Wasm32Wasi02,
            new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None))
            {
                PlainCoreModule = true,
            });

        Assert.Null(components.Request!.ManagedExecutableEntryPoint);
        Assert.True(components.Request.PlainCoreModule);
    }

    [Fact]
    public void RejectsNullBuildRequestThroughTheInterface()
    {
        var builder = AsBuilder(new ComponentBuilder(
            new RecordingDocumentReader(new([], [], [], [], "{}")),
            new RecordingWorldValidator(),
            new RecordingImportValidator(),
            new RecordingManifestBuilder(),
            new WitWorldSpecifierFormatter(),
            new RecordingPackager(), new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));

        Assert.Throws<ArgumentNullException>(() => builder.Build(null!));
    }

    [Fact]
    public void ConstructorRejectsEveryMissingCapability()
    {
        var document = new WitDocument([], [], [], [], "{}");
        var documents = new RecordingDocumentReader(document);
        var worlds = new RecordingWorldValidator();
        var imports = new RecordingImportValidator();
        var manifests = new RecordingManifestBuilder();
        var specifiers = new WitWorldSpecifierFormatter();
        var components = new RecordingPackager();

        Assert.Throws<ArgumentNullException>(() =>
            new ComponentBuilder(null!, worlds, imports, manifests, specifiers, components, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentBuilder(documents, null!, imports, manifests, specifiers, components, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentBuilder(documents, worlds, null!, manifests, specifiers, components, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentBuilder(documents, worlds, imports, null!, specifiers, components, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentBuilder(documents, worlds, imports, manifests, null!, components, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentBuilder(documents, worlds, imports, manifests, specifiers, null!, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentBuilder(documents, worlds, imports, manifests, specifiers, components, null!, new RecordingCommandExports()));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentBuilder(documents, worlds, imports, manifests, specifiers, components,
                new WitWorldSelector(new WitWorldSpecifierFormatter()), null!));
    }

    // The application and runtime modules' imports are checked against the import modules before any manifest is
    // written or anything is packaged, so an import a component cannot satisfy is named before the link.
    [Fact]
    public void ChecksTheImportModulesBeforeItBuildsAnything()
    {
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11", [], []);
        var imports = new RecordingImportValidator();
        var manifests = new RecordingManifestBuilder();
        var components = new RecordingPackager();
        var builder = AsBuilder(new ComponentBuilder(
            new RecordingDocumentReader(new WitDocument([], [], [world], [], "{}")),
            new RecordingWorldValidator(),
            imports,
            manifests,
            new WitWorldSpecifierFormatter(),
            components, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));
        var request = new ComponentBuildRequest(
            "application.wasm",
            "runtime.wasm",
            "command.wit",
            "command",
            "application.component.wasm",
            ComponentTarget.Wasm32Wasi02,
            new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None) { ImportModules = ["Lib.m"] });

        builder.Build(request);
        Assert.Same(request, imports.Request);

        imports.Failure = new InvalidOperationException("imports from Lib.m");
        var rejected = new RecordingManifestBuilder();
        var unpackaged = new RecordingPackager();
        var failing = AsBuilder(new ComponentBuilder(
            new RecordingDocumentReader(new WitDocument([], [], [world], [], "{}")),
            new RecordingWorldValidator(),
            imports,
            rejected,
            new WitWorldSpecifierFormatter(),
            unpackaged, new WitWorldSelector(new WitWorldSpecifierFormatter()), new RecordingCommandExports()));

        Assert.Same(imports.Failure, Assert.Throws<InvalidOperationException>(() => failing.Build(request)));
        Assert.Null(rejected.Inputs);
        Assert.Null(unpackaged.Request);
    }

    // A command's exports are checked against the selected world before anything is packaged.
    [Fact]
    public void ChecksTheCommandsExportsBeforeItPackagesAnything()
    {
        var world = new WitWorld(0, "command", "wasi:cli@0.2.11", [], []);
        var document = new WitDocument([], [], [world], [], "{}");
        var exports = new RecordingCommandExports { Failure = new InvalidOperationException("missing") };
        var components = new RecordingPackager();
        var builder = AsBuilder(new ComponentBuilder(new RecordingDocumentReader(document), new RecordingWorldValidator(),
            new RecordingImportValidator(), new RecordingManifestBuilder(), new WitWorldSpecifierFormatter(), components,
            new WitWorldSelector(new WitWorldSpecifierFormatter()), exports));
        var request = new ComponentBuildRequest("application.wasm", "runtime.wasm", "command.wit", "command",
            "application.component.wasm", ComponentTarget.Wasm32Wasi02,
            new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None));

        Assert.Same(exports.Failure, Assert.Throws<InvalidOperationException>(() => builder.Build(request)));

        Assert.Equal((request, document, world), exports.Checked);
        Assert.Null(components.Request);
    }

    private sealed class RecordingCommandExports : ICommandExportValidator
    {
        public Exception? Failure { get; init; }

        public (ComponentBuildRequest, WitDocument, WitWorld)? Checked { get; private set; }

        public void Validate(ComponentBuildRequest request, WitDocument document, WitWorld world)
        {
            Checked = (request, document, world);
            if (Failure is not null) throw Failure;
        }
    }

    private sealed class RecordingDocumentReader(WitDocument document) : IWitDocumentReader
    {
        public string? Path { get; private set; }

        public WitDocument Read(string witPath)
        {
            Path = witPath;
            return document;
        }
    }

    private static IComponentBuilder AsBuilder(object builder) =>
        (IComponentBuilder)builder;

    private sealed class RecordingWorldValidator : IWitWorldValidator
    {
        public WitDocument? Document { get; private set; }
        public WitWorld? World { get; private set; }

        public void Validate(WitDocument document, WitWorld world)
        {
            Document = document;
            World = world;
        }
    }

    private sealed class RecordingImportValidator : IComponentImportModuleValidator
    {
        public ComponentBuildRequest? Request { get; private set; }
        public Exception? Failure { get; set; }

        public void Validate(ComponentBuildRequest request)
        {
            Request = request;
            if (Failure is not null) throw Failure;
        }
    }

    private sealed class RecordingManifestBuilder : IComponentManifestBuilder
    {
        public ComponentManifest Manifest { get; } = new(
            1,
            "wasi:cli@0.2.11",
            "command",
            "wasm32",
            "0.2",
            "utf8",
            "digest",
            "wasm-tools",
            [],
            [],
            [],
            []);

        public WitDocument? Document { get; private set; }
        public WitWorld? World { get; private set; }
        public ComponentTarget? Target { get; private set; }
        public ComponentManifestInputs? Inputs { get; private set; }

        public ComponentManifest Build(
            WitDocument document,
            WitWorld world,
            ComponentTarget target,
            ComponentManifestInputs inputs)
        {
            Document = document;
            World = world;
            Target = target;
            Inputs = inputs;
            return Manifest;
        }
    }

    private sealed class RecordingPackager : IComponentPackager
    {
        public ComponentPackageRequest? Request { get; private set; }

        public void Package(ComponentPackageRequest request) => Request = request;
    }
}
