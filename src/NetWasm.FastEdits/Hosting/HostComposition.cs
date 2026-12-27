// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Checks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Diagnostics;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Nwc;
using NetWasm.FastEdits.Outlines;
using NetWasm.FastEdits.Placing;
using NetWasm.FastEdits.Rewriting;
using NetWasm.FastEdits.Sessions;
using NetWasm.Hosting.Build.HotReload;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.FastEdits.Hosting;

/// <summary>Puts the process together, once the C# compiler can be found.</summary>
internal static class HostComposition
{
    public static IServerSession Create(ISessionNoteReader notes, SessionNote first, Stream input, Stream output, TextWriter log)
    {
        ArgumentNullException.ThrowIfNull(notes);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(log);
        var clock = TimeProvider.System;
        var (files, texts, arguments) = (new FileStateReader(), new SourceTextReader(), new CompilerArgumentReader());
        var (inputs, generators, outliner) = (new InputChecker(files), new GeneratorRunner(), new AssemblyOutliner());
        var emitter = new AssemblyEmitter(new Win32ResourceFactory(), texts);
        var rewriter = new QuickRewriter(outliner, new MethodReplacer());
        var folders = new AssemblyFolderWriter();
        var tasks = new XamlTaskRunner(folders, Loaders(first.BuildFolder));
        var server = new ServerWriter(output);
        var opener = new SessionOpener(inputs, arguments, files, new ProjectLoader(arguments, texts, new AnalyzerReader(Loaders(first.CompilerFolder))),
            generators, emitter, new BuiltAssemblyReader(tasks, outliner, new RewrittenAssemblyReader(outliner)), clock);
        var handOver = new EditHandOver(new FileLocker(new FileLockFactory(), clock), inputs, new EditFolderWriter(folders), new EditFolderCleaner(), new NwcRunner(),
            new EditPlacementPlanner(new HotReloadProgramReader(), new HotReloadRecordUpdater(), new StartupFileUpdater(new HostFileJsonWriter()), new NameDigestReader()),
            new EditPlacer(new ChangedFileWriter()));
        var language = arguments.Read([.. first.CompilerArguments], first.ProjectFolder).PreferredUILang ?? CultureInfo.CurrentUICulture;
        var runner = new EditRunner(inputs, new SourceRefresher(files, new SourceReplacer(texts), new Pauser(), clock), new EditStarter(generators, emitter, new EditFinder()),
            rewriter, new LibraryChecker(), handOver, new BuildDiagnosticFormatter(language));
        var checker = new EveryChecker([new GeneratorChecker(), new XamlStepChecker(rewriter, tasks, outliner)]);
        var host = new SessionHost(notes, new LoadedCodeOpener(opener, inputs, first), new EditLoop(runner, new EditAnswerer(server), checker, clock), server, log);
        return new ServerSession(new ServerReader(input), host, clock, log);
    }

    private static Func<IEnumerable<string>, AnalyzerAssemblyLoader> Loaders(string shared) => files => new(shared, new AnalyzerFileFinder(files));
}
