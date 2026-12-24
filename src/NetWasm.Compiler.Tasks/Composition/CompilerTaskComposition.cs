// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.ComponentModel;
using NetWasm.Compiler.Tasks.JavaScriptHosts;
using NetWasm.Compiler.Tasks.MsBuild;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.Composition;

internal static class CompilerTaskComposition
{
    public static IInternalRuntimeExportReader CreateInternalRuntimeExportReader() => new InternalRuntimeExportReader();

    public static ICompilerArtifactManifestTaskRequestBuilder CreateArtifactManifestTaskRequestBuilder() =>
        new CompilerArtifactManifestTaskRequestBuilder(new ArtifactPathResolver());

    public static ICompilerArtifactManifestBuilder CreateArtifactManifestBuilder() =>
        new CompilerArtifactManifestBuilder(new Sha256ArtifactFileDigestCalculator(), new ArtifactPathResolver());

    public static ICompilerArtifactManifestWriter CreateArtifactManifestWriter() =>
        new CompilerArtifactManifestWriter();

    public static ICompilerArtifactManifestReader CreateArtifactManifestReader() =>
        new CompilerArtifactManifestReader();

    public static ICompilerArtifactManifestValidator CreateArtifactManifestValidator() =>
        new CompilerArtifactManifestValidator(
            CreateArtifactManifestBuilder(),
            CreateArtifactManifestReader());

    public static IComponentBuildSessionFactory CreateComponentBuildSessionFactory() =>
        new ComponentBuildSessionFactory(CreateComponentBuildSession);

    public static IRawModuleLinkSessionFactory CreateRawModuleLinkSessionFactory() =>
        new RawModuleLinkSessionFactory(CreateRawModuleLinkSession);

    public static IRawBindingSessionFactory CreateRawBindingSessionFactory() =>
        new RawBindingSessionFactory(CreateRawBindingSession);

    public static IWitFunctionProjectionSessionFactory
        CreateWitFunctionProjectionSessionFactory() =>
        new WitFunctionProjectionSessionFactory(CreateWitFunctionProjectionSession);

    public static IByteArtifactWriter CreateByteArtifactWriter() =>
        new ByteArtifactWriter();

    public static IWitWorkerContractWriter CreateWitWorkerContractWriter() =>
        new WitWorkerContractWriter(CreateByteArtifactWriter());

    public static IComponentManifestInputsReader CreateComponentManifestInputsReader() =>
        new ComponentManifestInputsReader(CreateHostInteropManifestReader());

    public static IComponentWitWorldSelector CreateComponentWitWorldSelector() =>
        new ComponentWitWorldSelector();

    public static ICompilerBuildMetadataReader CreateCompilerBuildMetadataReader() =>
        new CompilerBuildMetadataReader();

    public static ExternalToolCommand CreateWasmToolsCommand(
        string nodePath,
        string commandPath,
        string modulePath,
        string? nativePath = null) => ExternalToolCommand.ForWasmTools(nodePath, commandPath, modulePath, nativePath);

    public static BinaryenToolRunnerConfiguration CreateBinaryenConfiguration(
        string nodePath,
        string wasmOptPath,
        string wasmMergePath,
        string wasmCtorEvalPath,
        string? nativeWasmOptPath = null) => new(
            nodePath,
            [
                new(BinaryenToolIds.WasmOpt, wasmOptPath),
                new(BinaryenToolIds.WasmMerge, wasmMergePath),
                new(BinaryenToolIds.WasmCtorEval, wasmCtorEvalPath),
            ],
            string.IsNullOrWhiteSpace(nativeWasmOptPath)
                ? []
                : [new(BinaryenToolIds.WasmOpt, nativeWasmOptPath)]);

    public static IHostInteropManifestReader CreateHostInteropManifestReader() =>
        new HostInteropManifestReader();

    public static IComponentManifestWriter CreateComponentManifestWriter() =>
        new ComponentManifestWriter();

    public static IHostProgramFileWriter CreateHostProgramFileWriter()
    {
        var served = ServedWasiFunctions.All;
        var callees = new CompositeHostCalleeWriter(
            [new ModuleHostCalleeWriter(), new ServiceHostCalleeWriter(HostServices.All), new GlobalHostCalleeWriter()]);
        var servedCallees = new ServedFunctionCalleeWriter(ServedFunctionCalleeWriter.SuppliedFunction);
        var requests = new HttpWasiFunctionWriter(new FileSystemWasiFunctionWriter(
            FileSystemWasiFunctions.BuiltIn, new BuiltInFilesFinder(), new HostWasiFunctionWriter()));
        // What the app serves comes first, and of that the calls on its streams, files and requests: the writer after them
        // has only the functions the app itself has.
        var wasi = new AdapterWasiFunctionWriter(new ServedWasiStreamWriter(ServedWasiStreams.Calls, new FileSystemWasiFunctionWriter(
            FileSystemWasiFunctions.Served, new ServedFilesFinder(servedCallees),
            new ServedHttpWasiFunctionWriter(
                servedCallees, new ServedFunctionCalleeWriter(ServedFunctionCalleeWriter.SuppliedClass), requests,
                new ServedWasiFunctionWriter(served, servedCallees, new WaitingWasiFunctionWriter(requests))))));
        return new HostProgramFileWriter(
            CreateHostInteropManifestReader(),
            new HostModuleReader(
                new WasmFunctionImportReader(), new ModuleInterfaceSectionReader(), new WasmFunctionExportFinder()),
            new FirstUnsupportedHostFeatureFinder([
                new UnservableInterfaceFinder([
                    .. served.Keys, FileSystemWasiFunctions.Preopens, ServedHttpWasiFunctionWriter.Client, ServedHttpWasiFunctionWriter.Types,
                ]),
                new IncompleteServedGroupFinder(ServedHttpWasiFunctionWriter.Types, ServedHttpWasiFunctionWriter.Client),
                new UnsupportedInteropTypeFinder(),
                new UnsupportedHostServiceFinder(callees),
                new UnsupportedModuleImportFinder(wasi),
                new UngrantedCapabilityFinder(),
            ]),
            new HostProgramWriterFactory(wasi, callees),
            CreateByteArtifactWriter());
    }

    private static ComponentBuildSession CreateComponentBuildSession(
        ExternalToolCommand wasmToolsCommand,
        BinaryenToolRunnerConfiguration binaryenConfiguration,
        ILoggerProvider progress)
    {
        var services = CreateCompilerServices(wasmToolsCommand, binaryenConfiguration, progress);
        return new ComponentBuildSession(
            services,
            services.GetRequiredService<IComponentBuilder>());
    }

    private static RawModuleLinkSession CreateRawModuleLinkSession(
        ExternalToolCommand wasmToolsCommand,
        BinaryenToolRunnerConfiguration binaryenConfiguration,
        ILoggerProvider progress)
    {
        var services = CreateCompilerServices(wasmToolsCommand, binaryenConfiguration, progress);
        return new(
            services,
            services.GetRequiredService<IRawModuleLinker>());
    }

    private static RawBindingSession CreateRawBindingSession(
        ExternalToolCommand wasmToolsCommand)
    {
        var services = CreateCompilerServices(wasmToolsCommand);
        return new(
            services,
            services.GetRequiredService<IRawBuildImportSourceValidator>(),
            services.GetRequiredService<IRawAdapterWriter>(),
            services.GetRequiredService<IRawDeploymentFunctionProjector>());
    }

    private static WitFunctionProjectionSession CreateWitFunctionProjectionSession(
        ExternalToolCommand wasmToolsCommand)
    {
        var services = CreateCompilerServices(wasmToolsCommand);
        return new(
            services,
            services.GetRequiredService<IWitDocumentReader>(),
            services.GetRequiredService<NetWasm.Compiler.ComponentModel.Catalogs.IWitWorldFunctionProjector>(),
            services.GetRequiredService<IWitWorldSelector>());
    }

    private static ServiceProvider CreateCompilerServices(
        ExternalToolCommand wasmToolsCommand,
        BinaryenToolRunnerConfiguration? binaryenConfiguration = null,
        ILoggerProvider? progress = null)
    {
        var services = new ServiceCollection()
            .AddNetWasmCompiler();
        if (progress is not null)
        {
            services.AddLogging(logging => logging
                .AddProvider(progress)
                .AddFilter<MsBuildProgressLoggerProvider>(MsBuildProgressLoggerProvider.Shows));
        }
        services.RemoveAll<IWasmTools>();
        services.AddSingleton<IWasmTools>(serviceProvider =>
        {
            var tools = new ProcessWasmTools(
                serviceProvider.GetRequiredService<IExternalToolRunner>(),
                wasmToolsCommand);
            return CachingWasmToolsFactory.DefaultDirectory() is { } cache
                ? CachingWasmToolsFactory.Create(tools, wasmToolsCommand, cache)
                : tools;
        });
        if (binaryenConfiguration is not null)
        {
            services.RemoveAll<IBinaryenToolRunner>();
            services.AddSingleton<IBinaryenToolRunner>(serviceProvider =>
                new BinaryenToolRunner(
                    binaryenConfiguration,
                    serviceProvider.GetRequiredService<ISystemNodeCommandRunner>(),
                    serviceProvider.GetRequiredService<IExternalToolRunner>()));
        }
        return services.BuildServiceProvider();
    }
}
