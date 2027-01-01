// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Metadata.ManagedExecutables;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.Compiler.Tasks.Compilation;
using NetWasm.Compiler.Tasks.ComponentModel;
using NetWasm.Compiler.Tasks.JavaScriptHosts;
using NetWasm.Compiler.Tasks.MsBuild;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.Extensions.Logging;
using NetWasm.Hosting.Build.Digests;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.Composition;

internal static class CompilerTaskComposition
{
    public static IInternalRuntimeExportReader CreateInternalRuntimeExportReader() => new InternalRuntimeExportReader();

    public static ICompilerArtifactManifestTaskRequestBuilder CreateArtifactManifestTaskRequestBuilder() =>
        new CompilerArtifactManifestTaskRequestBuilder(new ArtifactPathResolver());

    public static ICompilerArtifactManifestBuilder CreateArtifactManifestBuilder(IFileDigestReader digests) =>
        new CompilerArtifactManifestBuilder(digests, new ArtifactPathResolver());

    public static ICompilerArtifactManifestWriter CreateArtifactManifestWriter() =>
        new CompilerArtifactManifestWriter();

    public static ICompilerArtifactManifestReader CreateArtifactManifestReader() =>
        new CompilerArtifactManifestReader();

    public static ICompilerArtifactManifestValidator CreateArtifactManifestValidator() =>
        new CompilerArtifactManifestValidator(
            CreateArtifactManifestBuilder(new FileDigestReader()),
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

    public static IManagedEntryPointReader CreateManagedEntryPointReader() =>
        new ManagedEntryPointReader(new ManagedExecutableEntryPointSelectorFactory().Create());

    public static IComponentWitWorldSelector CreateComponentWitWorldSelector() =>
        new ComponentWitWorldSelector();

    public static ILoadedCompilerEnder CreateLoadedCompilerEnder()
    {
        IRunningProcessReader processes = OperatingSystem.IsWindows()
            ? new WindowsRunningProcessReader(new WindowsProcessOpener())
            : new RunningProcessReader(OperatingSystem.IsLinux() ? new LinuxProgramPathReader() : new ModuleProgramPathReader(), new ProcessStartReader());
        return new LoadedCompilerEnder(new LoadedCompilerNoteFileReader(FileAttempts.OfThisSystem), new LoadedCompilerNoteFileDeleter(FileAttempts.OfThisSystem),
            new LoadedCompilerNoteFileRestorer(FileAttempts.OfThisSystem), processes,
            new LoadedCompilerCaller(new PipeConnector(), new MessageReader(), new MessageWriter(), new BuildVerdict(), TimeProvider.System),
            OperatingSystem.IsWindows() ? new ProcessHandleExitWaiter(new WindowsProcessOpener(), TimeProvider.System) : new ProcessExitWaiter(processes, TimeProvider.System),
            new ProcessEnder(processes), new PipeFileLocator(),
            OperatingSystem.IsWindows() ? new WindowsPipeFinder(WindowsPipeFinder.Folder) : new NoPipeFinder(), TimeProvider.System);
    }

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
        string? nativeWasmOptPath = null,
        int? maximumThreads = null) => new(
            nodePath,
            [
                new(BinaryenToolIds.WasmOpt, wasmOptPath),
                new(BinaryenToolIds.WasmMerge, wasmMergePath),
                new(BinaryenToolIds.WasmCtorEval, wasmCtorEvalPath),
            ],
            string.IsNullOrWhiteSpace(nativeWasmOptPath)
                ? []
                : [new(BinaryenToolIds.WasmOpt, nativeWasmOptPath)])
        {
            MaximumThreads = maximumThreads,
        };

    public static IHostInteropManifestReader CreateHostInteropManifestReader() =>
        new HostInteropManifestReader();

    public static IComponentManifestWriter CreateComponentManifestWriter() =>
        new ComponentManifestWriter();

    public static IHostProgramFileWriter CreateHostProgramFileWriter()
    {
        return new HostProgramFileWriter(
            CreateHostInteropManifestReader(),
            new HostModuleReader(
                new WasmFunctionImportReader(), new ModuleInterfaceSectionReader(), new WasmFunctionExportFinder()),
            HostProgramGeneratorFactory.Create(),
            CreateByteArtifactWriter());
    }

    public static ITypeNameFileWriter CreateTypeNameFileWriter() =>
        new TypeNameFileWriter(new SystemByteFileReader(), new TypeSymbolReader(), CreateByteArtifactWriter());

    private static ComponentBuildSession CreateComponentBuildSession(
        ExternalToolCommand wasmToolsCommand,
        BinaryenToolRunnerConfiguration binaryenConfiguration,
        ILoggerProvider progress,
        bool barebones)
    {
        var services = CreateCompilerServices(wasmToolsCommand, binaryenConfiguration, progress,
            barebones ? static services => services.UseBarebonesComponents() : null);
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
        ILoggerProvider? progress = null,
        Action<IServiceCollection>? configure = null)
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
                    WasmOptToolRunnerFactory.Create(
                        serviceProvider.GetRequiredService<IConfiguredExternalToolRunner>(),
                        binaryenConfiguration.MaximumThreads,
                        new WasmOptThreadLimitReporter(serviceProvider.GetRequiredService<ILoggerFactory>()
                            .CreateLogger(MsBuildProgressLoggerProvider.OptimizationCategory)))));
        }
        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }
}
