// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Metadata.ManagedExecutables;
using NetWasm.Compiler.Wasm.Emission.NativeInterop;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Cli;

internal interface ICompilerCli
{
    int Run(string[] arguments);
}

internal interface ICompilerCliCommand
{
    // The first argument that selects the command; compile has none.
    string Name { get; }

    FrozenSet<string> Options { get; }

    int Run(NwcArguments arguments);
}

// Selects the command and reads its arguments as csc does: the banner first,
// unless -nologo, then every argument error, or -help's summary, or the command.
internal sealed class CompilerCli(
    IEnumerable<ICompilerCliCommand> commands,
    INwcArgumentReader argumentReader,
    IConsole console,
    ILogger<CompilerCli> logger) : ICompilerCli
{
    private readonly Dictionary<string, ICompilerCliCommand> _commands =
        commands.ToDictionary(command => command.Name, StringComparer.Ordinal);
    private readonly INwcArgumentReader _argumentReader =
        argumentReader ?? throw new ArgumentNullException(nameof(argumentReader));
    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));
    private readonly ILogger<CompilerCli> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public int Run(string[] arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var named = arguments.Length != 0 && arguments[0].Length != 0 && _commands.ContainsKey(arguments[0]);
        var command = _commands[named ? arguments[0] : string.Empty];
        var read = _argumentReader.Read(named ? arguments[1..] : arguments, command.Options);
        if (!read.Flag("nologo"))
        {
            NwcBanner.Write(_console, NwcBanner.InformationalVersion());
        }
        foreach (var error in read.Errors)
        {
            _logger.Report(new CompilerDiagnostic(DiagnosticCode.InvalidCommandLine, error));
        }
        if (read.Errors.Length != 0)
        {
            _console.WriteLine(NwcHelp.Hint);
            return 1;
        }
        if (read.Flag("help") | read.Flag("?") | read.Flag("h") | read.Flag("-help"))
        {
            NwcHelp.Write(_console);
            return 0;
        }
        return command.Run(read);
    }
}

internal static class CompilerCliServiceCollectionExtensions
{
    public static IServiceCollection AddNetWasmCompilerCli(this IServiceCollection services, IConsole console)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(console);
        services.AddSingleton(console);
        services.AddLogging(logging => logging
            .AddProvider(new NwcConsoleLoggerProvider(console))
            .AddFilter<NwcConsoleLoggerProvider>(NwcConsoleLoggerProvider.Shows));
        services.AddSingleton<ICompileFilePlacer>(static _ => new EditFilePlacer(new CompileFilePlacer()));
        services.AddSingleton<ICompileRequestReader, CompileRequestReader>();
        services.AddSingleton<CompileCliCommand>();
        services.AddLoadedCompilers();
        services.AddSingleton<ICompilerCliCommand, ComponentizeCliCommand>();
        services.AddSingleton<INwcCompilerSessionFactory, NwcCompilerSessionFactory>();
        services.AddSingleton<IManagedExecutableEntryPointSelector>(static _ => new ManagedExecutableEntryPointSelectorFactory().Create());
        services.AddSingleton<IManagedEntryPointReader, ManagedEntryPointReader>();
        services.AddSingleton<ICompilerMetricsObserver, NwcTimingsObserver>();
        services.AddSingleton<CompilerArtifactWriter>();
        services.AddSingleton<IHotReloadBuildFileReader, HotReloadBuildFileReader>();
        services.AddSingleton<ICompilerArtifactWriter>(static provider => new NameDigestArtifactWriter(new RepeatedBuildArtifactWriter(
            provider.GetRequiredService<IHotReloadBuildFileReader>(),
            provider.GetRequiredService<CompilerArtifactWriter>(),
            new HotReloadBuildFileArtifactWriter(
                new PatchFileArtifactWriter(
                    provider.GetRequiredService<CompilerArtifactWriter>(),
                    provider.GetRequiredService<IBinaryFileWriter>(),
                    provider.GetRequiredService<IFileDeleter>()),
                provider.GetRequiredService<ITextFileWriter>(),
                provider.GetRequiredService<IFileDeleter>())),
            provider.GetRequiredService<ICompilerSymbolSidecarSelector>(),
            provider.GetRequiredService<ITextFileWriter>()));
        services.AddSingleton<ICompilerArtifactValidator, CompilerArtifactValidator>();
        services.AddSingleton<ICompilerSymbolSidecarSelector>(static _ => new ChangedSymbolSidecarSelector(new CompilerSymbolSidecarSelector(), new PlacedSymbolChecker()));
        services.AddSingleton<ICompilerRuntimeFeatureLister, CompilerRuntimeFeatureLister>();
        services.AddSingleton<ICompilerRuntimeLayoutBuilder, CompilerRuntimeLayoutBuilder>();
        services.AddSingleton<ICompilerMetadataSidecarBuilder, CompilerMetadataSidecarBuilder>();
        services.AddSingleton<ICompilerCallbackObjectWriter, CompilerCallbackObjectWriter>();
        services.AddSingleton<ILazyPieceWriter, LazyPieceWriter>();
        services.AddSingleton<ICoreModuleFileWriter, CoreModuleFileWriter>();
        services.AddSingleton<IManagedCompilerOptimizationOverridesParser, ManagedCompilerOptimizationOverridesParser>();
        services.AddSingleton<ICallReplacementListReader, CallReplacementListReader>();
        services.AddSingleton<IRestartReporter, RestartReporter>();
        services.AddSingleton<ITextFileReader, SystemTextFileReader>();
        services.AddSingleton<ITextFileWriter, SystemTextFileWriter>();
        services.AddSingleton<IBinaryFileWriter, SystemBinaryFileWriter>();
        services.AddSingleton<IFileDeleter, SystemFileDeleter>();
        services.AddSingleton<INativeCallbackSupportArtifactValidator,
            NativeCallbackSupportArtifactValidator>();
        services.AddSingleton<IComponentManifestInputReader,
            ComponentManifestInputReader>();
        services.AddSingleton<INwcResponseFileReader, NwcResponseFileReader>();
        services.AddSingleton<INwcArgumentReader, NwcArgumentReader>();
        services.AddSingleton<ICompilerCli, CompilerCli>();
        services.AddSingleton<INativeFrameReader, StackTraceNativeFrameReader>();
        services.AddSingleton<IUnhandledFailureDiagnosticFactory, UnhandledFailureDiagnosticFactory>();
        return services;
    }
}
