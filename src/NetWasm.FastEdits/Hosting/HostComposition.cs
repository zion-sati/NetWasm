// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.FastEdits.Checks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Diagnostics;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Environments;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Nwc;
using NetWasm.FastEdits.Outlines;
using NetWasm.FastEdits.Placing;
using NetWasm.FastEdits.Projects;
using NetWasm.FastEdits.Rewriting;
using NetWasm.FastEdits.Sessions;
using NetWasm.Hosting.Build.HotReload;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.FastEdits.Hosting;

/// <summary>Puts the process together, once the C# compiler can be found.</summary>
internal static class HostComposition
{
    // Of Linux and macOS. No build on Windows makes edits yet.
    private static readonly ImmutableArray<string> SystemFolders = ["/usr", "/lib", "/lib64", "/System", "/Library", "/opt/homebrew", "/home/linuxbrew/.linuxbrew", "/nix/store", "/gnu/store"];
    // Above shared/Microsoft.NETCore.App/<version>.
    private static readonly string DotNetFolder = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));

    public static (ISessionOpener Opener, IEditLoop Edits) Create(SessionNote first, IServerWriter server)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(server);
        var clock = TimeProvider.System;
        var (files, texts, arguments) = (new FileStateReader(), new SourceTextReader(), new CompilerArgumentReader());
        var (inputs, generators, outliner) = (new InputChecker(files), new GeneratorRunner(), new AssemblyOutliner());
        var emitter = new AssemblyEmitter(new Win32ResourceFactory(), texts);
        var rewriter = new QuickRewriter(outliner, new MethodReplacer());
        var folders = new AssemblyFolderWriter();
        var (tasks, rewritten) = (new XamlTaskRunner(folders, new TaskLoader(first.BuildFolder)), new RewrittenAssemblyReader(outliner));
        var opener = new SessionOpener(inputs, arguments, files, new ProjectLoader(arguments, texts, new AnalyzerReader(Loaders(first.CompilerFolder))),
            generators, emitter, new BuiltAssemblyReader(tasks, outliner, rewritten), clock);
        var handOver = new EditHandOver(new FileLocker(new FileLockFactory(), clock), inputs, new EditFolderWriter(folders), new EditFolderCleaner(), new NwcRunner(),
            new EditPlacementPlanner(new HotReloadProgramReader(), new HotReloadRecordUpdater(), new StartupFileUpdater(new HostFileJsonWriter()), new NameDigestReader()),
            new EditPlacer(new ChangedFileWriter()));
        var language = arguments.Read([.. first.CompilerArguments], first.ProjectFolder).PreferredUILang ?? CultureInfo.CurrentUICulture;
        var runner = new EditRunner(inputs, new SourceFinder(new ProjectItemReader(), new SourceLister(texts), new SearchedFileFinder()), new SourceRefresher(files, new SourceReplacer(texts), new Pauser(), clock), new EditStarter(generators, emitter, new EditFinder()),
            new ProgramMaker(rewriter, tasks, rewritten), new LibraryChecker(), handOver, new BuildDiagnosticFormatter(language));
        var paths = new ArtifactPathResolver();
        var code = new LoadedCodeReader(NativeModules(), paths, Environment.ProcessPath!);
        var loaded = new LoadedCodeChecker(code, files, paths, code.Read(), DotNetFolder, AppContext.BaseDirectory, SystemFolders);
        var checker = new EveryChecker([new GeneratorChecker(), new XamlStepChecker(rewriter, tasks, outliner), loaded]);
        var (memory, processNote) = (new LastMemoryWriter(static () => Environment.WorkingSet), Path.Combine(first.Build.Folder, EditProcessNames.Note));
        var reporter = new MemoryNotingReporter(new EditAnswerer(server), memory, processNote);
        var noting = new MemoryNotingOpener(new LoadedCodeOpener(new EnvironmentOpener(opener), inputs, loaded, first), new LargerMemoryWriter(memory, new LastMemoryReader(), new LastMemoryChecker(clock), static () => Environment.WorkingSet), processNote);
        return (noting, new EditLoop(runner, reporter, checker, clock));
    }

    internal static INativeModuleReader NativeModules() =>
        OperatingSystem.IsMacOS() ? new DyldModuleReader(NativeDyld.CountImages, NativeDyld.GetImageName) : new ProcessModuleReader();

    private static Func<IEnumerable<string>, AnalyzerAssemblyLoader> Loaders(string shared) => files => new(shared, new AnalyzerFileFinder(files));
}
