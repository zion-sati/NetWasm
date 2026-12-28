// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.ProgramCopies;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal static class LoadedCompilerServiceCollectionExtensions
{
    public static IServiceCollection AddLoadedCompilers(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(static _ => CompilerProgram.Started(Environment.ProcessPath!, Environment.GetCommandLineArgs()[0]));
        if (OperatingSystem.IsWindows()) services.AddWindowsLoadedCompilers();
        else services.AddUnixLoadedCompilers(OperatingSystem.IsLinux());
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
            Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(static variable => (string)variable.Key, static variable => (string)variable.Value!),
            provider.GetRequiredService<ICompilerProgramDescriber>(),
            provider.GetRequiredService<ICommandLineDescriber>(),
            provider.GetRequiredService<IEnvironmentDescriber>(),
            provider.GetRequiredService<ITextListDigester>()));
        services.AddSingleton<IFileAttempts>(static _ => FileAttempts.OfThisSystem);
        services.AddSingleton<ILoadedCompilerNoteFileReader, LoadedCompilerNoteFileReader>();
        services.AddSingleton<ILoadedCompilerNoteFileDeleter, LoadedCompilerNoteFileDeleter>();
        services.AddSingleton<ILoadedCompilerNoteFileRestorer, LoadedCompilerNoteFileRestorer>();
        services.AddSingleton<ILoadedCompilerNoteReader, LoadedCompilerNoteReader>();
        services.AddSingleton<ILoadedCompilerNoteWriter, LoadedCompilerNoteWriter>();
        services.AddSingleton<IEditVerdict, BuildVerdict>();
        services.AddSingleton<ILoadedCompilerCaller, LoadedCompilerCaller>();
        services.AddSingleton<IPipeFileLocator, PipeFileLocator>();
        services.AddSingleton<IEndReasonWriter, EndReasonWriter>();
        services.AddSingleton<IEndReasonTaker, EndReasonTaker>();
        services.AddSingleton<IUnhandledFailureWatcher>(static _ => UnhandledFailureWatcher.OfThisProcess());
        services.AddSingleton<IDevelopmentServerFinder, DevelopmentServerFinder>();
        services.AddSingleton<ILoadedCompilerEnder, LoadedCompilerEnder>();
        services.AddSingleton<ITakeoverChecker, TakeoverChecker>();
        services.AddSingleton<IProjectTaker, ProjectTaker>();
        services.AddSingleton<IPipeNameChecker, PipeNameChecker>();
        services.AddSingleton<ILastMemoryReader, LastMemoryReader>();
        services.AddSingleton<ILastMemoryChecker, LastMemoryChecker>();
        services.AddSingleton<ILastMemoryWriter>(static _ => new LastMemoryWriter(LargestMemory.OfThisProcess));
        services.AddSingleton<IEditProcessReader, EditProcessReader>();
        services.AddSingleton<IMemoryRoomChecker, MemoryRoomChecker>();
        services.AddSingleton<LoadedCompilerStarter>();
        services.AddSingleton<ILoadedCompilerStarter>(static provider => new OptionalLoadedCompilerStarter(
            new TellingLoadedCompilerStarter(provider.GetRequiredService<LoadedCompilerStarter>(), provider.GetRequiredService<IEndReasonTaker>(), provider.GetRequiredService<IConsole>()),
            provider.GetRequiredService<IConsole>()));
        services.AddSingleton<IPipeCreator, UserPipeCreator>();
        services.AddSingleton<IServedCompileRunner>(static provider =>
            new ServedCompileRunner(provider.GetRequiredService<IHeldCompileTaker>(), provider.GetRequiredService<HeldCompileSlot>(), provider.GetRequiredService<WorkAfterAnswer>(), ServedCompileComposition.RunAlone));
        services.AddSingleton<IProjectFilesGuardFactory, NoteGuardFactory>();
        services.AddHeldCompiles();
        services.AddSingleton<IAheadReader>(static provider => new AheadReader(provider.GetRequiredService<IHeldCompileKeeper>(),
            arguments => ReadAheadComposition.Read(arguments, provider.GetRequiredService<HeldCompileSlot>())));
        services.AddSingleton<IRequestReader, RequestReader>();
        services.AddSingleton<RequestServer>();
        services.AddSingleton<IRequestServer>(static provider =>
            new ProjectRequestServer(provider.GetRequiredService<IProjectFolderChecker>(), provider.GetRequiredService<RequestServer>()));
        services.AddSingleton<IEndingConditionFactory, EndingConditionFactory>();
        services.AddSingleton<IFileLockFactory, FileLockFactory>();
        services.AddSingleton<IFileLocker, FileLocker>();
        services.AddSingleton<ILockGuardFactory, LockGuardFactory>();
        services.AddSingleton<ILoadedCompilerAskerFactory, LoadedCompilerAskerFactory>();
        // What an edit compiles is kept only if whoever asked for it says so.
        services.AddSingleton(static provider => new InputVerdict(provider.GetRequiredService<IConsole>(), static () => Console.In, InputVerdict.Limit));
        services.AddSingleton<IEditCompiler>(static provider => new EditCompiler(
            provider.GetRequiredService<ILoadedCompilerAskerFactory>().Create(new LoadedCompilerCaller(
                provider.GetRequiredService<IPipeConnector>(),
                provider.GetRequiredService<IMessageReader>(),
                provider.GetRequiredService<IMessageWriter>(),
                provider.GetRequiredService<InputVerdict>(),
                provider.GetRequiredService<TimeProvider>())),
            provider.GetRequiredService<ILoadedCompilerEnder>(),
            provider.GetRequiredService<IServedCompileRunner>(),
            provider.GetRequiredService<WorkAfterAnswer>(),
            provider.GetRequiredService<InputVerdict>(),
            provider.GetRequiredService<ILoadedCompilerStarter>()));
        services.AddSingleton<ICompilerCliCommand>(static provider => new EditCliCommand(
            new AskingCompileCliCommand(
                provider.GetRequiredService<CompileCliCommand>(),
                provider.GetRequiredService<ILoadedCompilerAskerFactory>().Create(provider.GetRequiredService<ILoadedCompilerCaller>()),
                provider.GetRequiredService<ILoadedCompilerEnder>(),
                provider.GetRequiredService<ILoadedCompilerStarter>(),
                provider.GetRequiredService<IProjectTaker>(),
                provider.GetRequiredService<IConsole>()),
            provider.GetRequiredService<IFileLocker>(),
            provider.GetRequiredService<ILockGuardFactory>(),
            provider.GetRequiredService<IEditCompiler>()));
        services.AddSingleton<ICompilerCliCommand>(static provider => new LoadedCompilerCliCommand(
            static () => Console.In,
            provider.GetRequiredService<INwcArgumentReader>(),
            provider.GetRequiredService<ILoadedCompilerVersionReader>(),
            provider.GetRequiredService<IConnectionListenerFactory>(),
            provider.GetRequiredService<IRequestServer>(),
            provider.GetRequiredService<WorkAfterAnswer>(),
            provider.GetRequiredService<IAheadReader>(),
            provider.GetRequiredService<IUnusedMemoryReleaser>(),
            provider.GetRequiredService<ILastMemoryWriter>(),
            provider.GetRequiredService<IEndingConditionFactory>(),
            provider.GetRequiredService<ILoadedCompilerNoteReader>(),
            provider.GetRequiredService<IEndReasonWriter>(),
            provider.GetRequiredService<IUnhandledFailureWatcher>(),
            provider.GetRequiredService<IFileDeleter>()));
        return services;
    }

    [SupportedOSPlatform("windows")]
    private static void AddWindowsLoadedCompilers(this IServiceCollection services)
    {
        var userFolder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        services.AddSingleton<IProjectFolderChecker, ProjectPathChecker>();
        services.AddSingleton<IWindowsUserRightsReader, WindowsUserRightsReader>();
        services.AddSingleton<IWindowsClientRightsReader, WindowsClientRightsReader>();
        services.AddSingleton<IClientRightsChecker, WindowsClientRightsChecker>();
        services.AddSingleton<IWindowsProcessOpener, WindowsProcessOpener>();
        services.AddSingleton<IRunningProcessReader, WindowsRunningProcessReader>();
        services.AddSingleton<IProcessExitWaiter, ProcessHandleExitWaiter>();
        services.AddSingleton<IPipeFinder>(static _ => new WindowsPipeFinder(WindowsPipeFinder.Folder));
        services.AddSingleton<ILocalFolderChecker, LocalFolderChecker>();
        services.AddSingleton<IFolderUserReader, WindowsFolderUserReader>();
        services.AddSingleton<IClosedFolderCreator, WindowsClosedFolderCreator>();
        services.AddSingleton<IClosedFolderChecker, WindowsClosedFolderChecker>();
        services.AddSingleton<IFileContentComparer, FileContentComparer>();
        services.AddSingleton<ICheckedCopier>(static provider =>
            new RepeatedCopier(new CheckedCopier(provider.GetRequiredService<IFileContentComparer>()), TimeSpan.FromMilliseconds(100)));
        services.AddSingleton<IUnusedCopyRemover, UnusedCopyRemover>();
        services.AddSingleton<IUserFolderMaker>(provider => new UserFolderMaker(userFolder,
            provider.GetRequiredService<ILocalFolderChecker>(),
            provider.GetRequiredService<IClosedFolderCreator>(),
            provider.GetRequiredService<IClosedFolderChecker>()));
        services.AddSingleton<IProgramPlacer>(provider => new CopiedProgramPlacer(userFolder,
            provider.GetRequiredService<ITextListDigester>(),
            provider.GetRequiredService<IUserFolderMaker>(),
            provider.GetRequiredService<ICheckedCopier>(),
            provider.GetRequiredService<IUnusedCopyRemover>()));
        services.AddSingleton<IConnectionListenerFactory>(static provider =>
            new AwayListenerFactory(new PipeListenerFactory(provider.GetRequiredService<IPipeCreator>()), AppContext.BaseDirectory));
    }

    internal static void AddUnixLoadedCompilers(this IServiceCollection services, bool isLinux)
    {
        services.AddSingleton<IProjectFolderChecker>(static _ => new ProjectFolderChecker(static () => Environment.CurrentDirectory));
        services.AddSingleton<IClientRightsChecker, SameUserRightsChecker>();
        if (isLinux) services.AddSingleton<IProgramPathReader, LinuxProgramPathReader>();
        else services.AddSingleton<IProgramPathReader, ModuleProgramPathReader>();
        services.AddSingleton<IProcessStartReader, ProcessStartReader>();
        services.AddSingleton<IRunningProcessReader, RunningProcessReader>();
        services.AddSingleton<IProcessExitWaiter, ProcessExitWaiter>();
        services.AddSingleton<IPipeFinder, NoPipeFinder>();
        services.AddSingleton<IProgramPlacer, OwnProgramPlacer>();
        services.AddSingleton<IConnectionListenerFactory, PipeListenerFactory>();
    }
}
