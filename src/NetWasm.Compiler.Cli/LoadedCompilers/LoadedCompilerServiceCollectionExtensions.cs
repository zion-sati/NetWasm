// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal static class LoadedCompilerServiceCollectionExtensions
{
    public static IServiceCollection AddLoadedCompilers(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(static _ => CompilerProgram.Started(Environment.ProcessPath!, Environment.GetCommandLineArgs()[0]));
        services.AddSingleton<IRunningProcessReader, RunningProcessReader>();
        if (OperatingSystem.IsWindows()) services.AddSingleton<IProcessExitWaiter, ProcessHandleExitWaiter>();
        else services.AddSingleton<IProcessExitWaiter, ProcessExitWaiter>();
        services.AddSingleton<IProcessEnder, ProcessEnder>();
        services.AddSingleton<IProcessStarter, ProcessStarter>();
        services.AddSingleton<IMachineMemoryReader, MachineMemoryReader>();
        services.AddSingleton<IPipeConnector, PipeConnector>();
        services.AddSingleton<IMessageReader, MessageReader>();
        services.AddSingleton<IMessageWriter, MessageWriter>();
        services.AddSingleton<ITextListDigester, TextListDigester>();
        services.AddSingleton<ICompilerProgramDescriber, CompilerProgramDescriber>();
        services.AddSingleton<ICommandLineDescriber, CommandLineDescriber>();
        services.AddSingleton<IEnvironmentDescriber, EnvironmentDescriber>();
        services.AddSingleton<ILoadedCompilerVersionReader>(static provider => new LoadedCompilerVersionReader(
            provider.GetRequiredService<CompilerProgram>(),
            Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(static variable => (string)variable.Key, static variable => (string)variable.Value!),
            provider.GetRequiredService<ICompilerProgramDescriber>(),
            provider.GetRequiredService<ICommandLineDescriber>(),
            provider.GetRequiredService<IEnvironmentDescriber>(),
            provider.GetRequiredService<ITextListDigester>()));
        services.AddSingleton<ILoadedCompilerNoteReader, LoadedCompilerNoteReader>();
        services.AddSingleton<ILoadedCompilerNoteWriter, LoadedCompilerNoteWriter>();
        services.AddSingleton<ILoadedCompilerCaller, LoadedCompilerCaller>();
        services.AddSingleton<IPipeFileLocator, PipeFileLocator>();
        services.AddSingleton<ILoadedCompilerEnder, LoadedCompilerEnder>();
        services.AddSingleton<IPipeNameChecker, PipeNameChecker>();
        services.AddSingleton<IMemoryRoomChecker, MemoryRoomChecker>();
        services.AddSingleton<ILoadedCompilerStarter, LoadedCompilerStarter>();
        services.AddSingleton<IPipeCreator, UserPipeCreator>();
        services.AddSingleton<IConnectionListenerFactory, PipeListenerFactory>();
        services.AddSingleton<IServedCompileRunner>(static provider =>
            new ServedCompileRunner(provider.GetRequiredService<ILoadedCompilerNoteReader>(), provider.GetRequiredService<IHeldCompileTaker>(),
                provider.GetRequiredService<WorkAfterAnswer>(), ServedCompileComposition.Run));
        services.AddHeldCompiles();
        services.AddSingleton<IAheadReader>(static provider => new AheadReader(provider.GetRequiredService<IHeldCompileKeeper>(), ReadAheadComposition.Read));
        services.AddSingleton<IRequestReader, RequestReader>();
        services.AddSingleton<IRequestServer, RequestServer>();
        services.AddSingleton<IEndingConditionFactory, EndingConditionFactory>();
        services.AddSingleton<ICompilerCliCommand>(static provider => new AskingCompileCliCommand(
            provider.GetRequiredService<CompileCliCommand>(),
            new RunningLoadedCompilerReader(provider.GetRequiredService<ILoadedCompilerNoteReader>(), provider.GetRequiredService<IRunningProcessReader>()),
            provider.GetRequiredService<ILoadedCompilerVersionReader>(),
            provider.GetRequiredService<ILoadedCompilerCaller>(),
            provider.GetRequiredService<ILoadedCompilerEnder>(),
            provider.GetRequiredService<ILoadedCompilerStarter>(),
            provider.GetRequiredService<IConsole>()));
        services.AddSingleton<ICompilerCliCommand>(static provider => new LoadedCompilerCliCommand(
            static () => Console.In,
            provider.GetRequiredService<INwcArgumentReader>(),
            provider.GetRequiredService<ILoadedCompilerVersionReader>(),
            provider.GetRequiredService<IConnectionListenerFactory>(),
            provider.GetRequiredService<IRequestServer>(),
            provider.GetRequiredService<WorkAfterAnswer>(),
            provider.GetRequiredService<IAheadReader>(),
            provider.GetRequiredService<IUnusedMemoryReleaser>(),
            provider.GetRequiredService<IEndingConditionFactory>(),
            provider.GetRequiredService<ILoadedCompilerNoteReader>(),
            provider.GetRequiredService<IFileDeleter>()));
        return services;
    }
}
