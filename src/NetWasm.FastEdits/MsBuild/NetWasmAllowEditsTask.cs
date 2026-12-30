// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Build.Framework;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Environments;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.Nwc;
using NetWasm.FastEdits.Placing;
using NetWasm.FastEdits.Projects;
using NetWasm.FastEdits.Rewriting;
using NetWasm.FastEdits.Sessions;
using MsBuildTask = Microsoft.Build.Utilities.Task;

namespace NetWasm.FastEdits.MsBuild;

/// <summary>Leaves all that the next edit needs of this build, as its last step. Whatever goes wrong here costs only the fast edits.</summary>
public sealed class NetWasmAllowEditsTask : MsBuildTask
{
    // Of an item that is a file of a list which Avalonia's task gets.
    private const string Parameter = "Parameter";
    // Of an item that is a value of that task, or of the build.
    internal const string Value = "Value";

    private readonly IBuildEnder _builds;
    private readonly IInputStateFinder _inputs;
    private readonly ICodeFileFinder _code;
    private readonly IEnvironmentNoter _environment;
    private readonly IProgramVersionReader _versions;
    private readonly ISiteMapReader _maps;

    public NetWasmAllowEditsTask()
        : this(new BuildEnder(new FileLocker(new FileLockFactory(), TimeProvider.System)), new InputStateFinder(new FileStateReader(), new FileDigester(), TimeProvider.System), new CodeFileFinder(), new EnvironmentNoter(new EnvironmentDescriber()), new ProgramVersionReader(), new SiteMapReader())
    {
    }

    internal NetWasmAllowEditsTask(IBuildEnder builds, IInputStateFinder inputs, ICodeFileFinder code, IEnvironmentNoter environment, IProgramVersionReader versions, ISiteMapReader maps)
    {
        _builds = builds ?? throw new ArgumentNullException(nameof(builds));
        _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
        _code = code ?? throw new ArgumentNullException(nameof(code));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _versions = versions ?? throw new ArgumentNullException(nameof(versions));
        _maps = maps ?? throw new ArgumentNullException(nameof(maps));
    }

    /// <summary>The folder of the project's edits.</summary>
    [Required]
    public string Folder { get; set; } = "";

    /// <summary>The program that the development server starts for the edits. It is in the package that this build uses.</summary>
    [Required]
    public string Program { get; set; } = "";

    /// <summary>What <see cref="NetWasmEndEditsTask"/> gave this build.</summary>
    [Required]
    public string Identity { get; set; } = "";

    [Required]
    public string ProjectDirectory { get; set; } = "";

    [Required]
    public string Project { get; set; } = "";

    /// <summary>The program's assembly under obj.</summary>
    [Required]
    public string Assembly { get; set; } = "";

    /// <summary>What <see cref="NetWasmNoteCSharpCompileTask"/> wrote.</summary>
    [Required]
    public string CSharpNotePath { get; set; } = "";

    /// <summary>What <see cref="NetWasmNoteInputsTask"/> wrote.</summary>
    [Required]
    public string InputsNotePath { get; set; } = "";

    [Required]
    public string CompilerFolder { get; set; } = "";

    [Required]
    public string BuildFolder { get; set; } = "";

    [Required]
    public string NwcPath { get; set; } = "";

    /// <summary>The response file that nwc's step wrote for edits.</summary>
    [Required]
    public string NwcArgumentsPath { get; set; } = "";

    /// <summary>The .NET host, for an nwc that is no program by itself.</summary>
    [Required]
    public string DotNetPath { get; set; } = "";

    /// <summary>Avalonia's task, or empty if the project has no XAML.</summary>
    public string? XamlTaskPath { get; set; }

    public ITaskItem[] XamlTaskValues { get; set; } = [];

    public ITaskItem[] XamlTaskFiles { get; set; } = [];

    [Required]
    public string CoreModulePath { get; set; } = "";

    [Required]
    public string InteropManifestPath { get; set; } = "";

    [Required]
    public string CompilerMetadataPath { get; set; } = "";

    [Required]
    public string ModulePath { get; set; } = "";

    [Required]
    public string ModuleSitePath { get; set; } = "";

    /// <summary>The site's map. The build files of another package may not give it.</summary>
    public string? SiteMapPath { get; set; }

    public string? TypeSymbolsPath { get; set; }

    public string? MethodSymbolsPath { get; set; }

    [Required]
    public string StartupPath { get; set; } = "";

    [Required]
    public string RecordPath { get; set; } = "";

    [Required]
    public string RecordSitePath { get; set; } = "";

    /// <summary>All that the build read, except files that are C# sources and nothing else, and <see cref="Items"/>.</summary>
    [Required]
    public ITaskItem[] Files { get; set; } = [];

    /// <summary>The project's own items, such as content. The .NET SDK takes most of them from the project's folder by itself.</summary>
    public ITaskItem[] Items { get; set; } = [];

    /// <summary>The project's output folder. If it is not called bin, <see cref="Items"/> have what the build wrote there. References can be there too, in a folder that projects share.</summary>
    [Required]
    public string OutputFolder { get; set; } = "";

    public ITaskItem[] Analyzers { get; set; } = [];

    /// <summary>What <see cref="NetWasmViewProjectTask"/> found: where new C# files can belong to the project.</summary>
    public ITaskItem[] Folders { get; set; } = [];

    /// <summary>The C# files that the build compiled.</summary>
    public ITaskItem[] Sources { get; set; } = [];

    /// <summary>Those that the project names.</summary>
    public ITaskItem[] NamedSources { get; set; } = [];

    /// <summary>Whether <see cref="NetWasmViewProjectTask"/> found that an evaluation tells what a new C# file is for the project.</summary>
    public bool TakesNewFiles { get; set; }

    /// <summary>The properties that the build was given.</summary>
    public ITaskItem[] Properties { get; set; } = [];

    /// <summary>What each build or a condition of the project looks for and did not find.</summary>
    public ITaskItem[] Missing { get; set; } = [];

    /// <summary>The C# files and folders that a condition of the project looks for and found.</summary>
    public ITaskItem[] Found { get; set; } = [];

    /// <summary>The list of the files that the development server watches, in place of dotnet watch.</summary>
    [Required]
    public string WatchedListPath { get; set; } = "";

    /// <summary>Why an edit could show something else than a build, if it could.</summary>
    public string? Obstacle { get; set; }

    /// <summary>Why <see cref="NetWasmNoteInputsTask"/> left no note, if so.</summary>
    public string? InputsFailure { get; set; }

    /// <summary>Why <see cref="NetWasmNoteCSharpCompileTask"/> left no note, if so.</summary>
    public string? CSharpFailure { get; set; }

    /// <summary>Why nwc's step left no arguments, if so.</summary>
    public string? NwcFailure { get; set; }

    public override bool Execute()
    {
        try
        {
            if (Obstacle is { Length: > 0 })
            {
                Log.LogMessage(MessageImportance.High, $"NetWasm: Each edit of a C# file is a build. {Obstacle} If the page does not depend on it, set NetWasmFastEdits to true.");
                return true;
            }
            // What is there instead can be of an earlier build.
            if (new[] { InputsFailure, CSharpFailure, NwcFailure }.FirstOrDefault(static failure => failure is { Length: > 0 }) is { } missing) throw new NoFastEditsException(missing);
            var version = Version();
            // The page would wait for them, load again and stay empty.
            if (!HasPatches()) throw Refuse("The site's files do not include the patches of an edit.");
            if (!File.Exists(Full(NwcArgumentsPath))) throw Refuse("The step of nwc left no arguments for an edit.");
            _builds.End(Path.GetFullPath(Folder), Note() with { Program = version });
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or JsonException or BadImageFormatException or NoFastEditsException)
        {
            Log.LogMessage(MessageImportance.High, $"NetWasm: The next edits of C# need whole builds: {failure.Message}");
        }
        return true;
    }

    // MSBuild can go on with tasks that it loaded before from another package.
    private Guid Version() => _versions.Read(Full(Program)) is var version && version == SessionNote.ThisProgram
        ? version
        : throw Refuse("The tasks are of another version of NetWasm.");

    private bool HasPatches() => SiteMapPath is { Length: > 0 } map && !new[] { ModuleSitePath + ".patch.wasm", ModuleSitePath + ".load.wasm" }.Except(_maps.Read(Full(map))).Any();

    private NoFastEditsException Refuse(string reason) =>
        new($"{reason} MSBuild loaded {typeof(NetWasmAllowEditsTask).Assembly.Location}, and the project uses {Full(Program)}. \"dotnet build-server shutdown\" ends an MSBuild that still has another package.");

    private SessionNote Note()
    {
        var csharp = BuildNoteReader.Read(CSharpNotePath, SessionNoteJsonContext.Default.CSharpNote);
        var inputs = BuildNoteReader.Read(InputsNotePath, SessionNoteJsonContext.Default.InputsNote);
        if (inputs.Build != Identity) throw new JsonException($"{InputsNotePath} is of another build.");
        // Nobody would notice another one like it.
        if (Paths(Sources).Except(Paths(NamedSources)).FirstOrDefault(source => !OwnFolder.Has(inputs, source)) is { } unnamed) throw new NoFastEditsException($"No project file names {unnamed}.");
        // Each build would change what counts as an input of the edits.
        if (OwnFolder.Has(Full(OutputFolder), Path.Join(Full(ProjectDirectory), "any"))) throw new NoFastEditsException($"The build writes into {Full(OutputFolder)}, where the project's own files are.");
        // dotnet watch would leave the C# files to a server that knows nothing of them, and a save would do nothing at all.
        var watched = Paths(File.ReadLines(Full(WatchedListPath)).Where(IsCSharp)).ToHashSet();
        if (watched.Count == 0) throw new NoFastEditsException("The list of the C# files to watch is empty.");
        if (Paths(Sources).FirstOrDefault(source => !watched.Contains(source) && !OwnFolder.Has(inputs, source)) is { } unwatched) throw new NoFastEditsException($"The list of the C# files to watch lacks {unwatched}.");
        var isProgram = !NwcPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
        var arguments = "@" + Full(NwcArgumentsPath);
        var nwc = new NwcCommand(isProgram ? Full(NwcPath) : Full(DotNetPath), isProgram ? [arguments] : [Full(NwcPath), arguments], Full(ProjectDirectory), ImmutableDictionary<string, string>.Empty);
        var site = new EditSite(Full(CoreModulePath), Full(InteropManifestPath), Full(CompilerMetadataPath), Full(ModulePath), ModuleSitePath, Known(TypeSymbolsPath), Known(MethodSymbolsPath),
            Full(StartupPath), Full(RecordPath), RecordSitePath);
        var tasks = Analyzers.Select(static analyzer => analyzer.ItemSpec).Concat(XamlTaskPath is { Length: > 0 } task ? [task] : []);
        // The process gives the folder, what tells this file from a later one, and the values of the variables by itself.
        return new(Identity, new("", ImmutableDictionary<string, FileState>.Empty, Path.GetFileNameWithoutExtension(Assembly), nwc, site) { Evaluation = Evaluation(inputs) }, Full(CompilerFolder), Full(BuildFolder), csharp.Arguments,
            Full(ProjectDirectory), csharp.Output, csharp.Started, Full(Assembly), XamlTask(), _environment.Note(), [.. Paths(Folders)], inputs.OwnFolder,
            _inputs.Find(inputs, Paths(Files).Union(Paths(Items).Where(file => !OwnFolder.Has(Full(OutputFolder), file))).Append(Full(NwcArgumentsPath)))
                .SetItems(Asked(Missing, inputs).Where(path => !OwnFolder.Has(Full(OutputFolder), path)).Select(static path => KeyValuePair.Create(path, FileState.Missing))), _inputs.Find(inputs, Paths(_code.Find(tasks, CompilerFolder, BuildFolder))));
    }

    private ProjectEvaluation? Evaluation(InputsNote inputs) => TakesNewFiles
        ? new(Full(DotNetPath), Full(BuildFolder), Full(Project), Properties.ToImmutableDictionary(static item => item.ItemSpec, static item => item.GetMetadata(Value)), inputs.OwnFolder,
            [.. Asked(Found, inputs)])
        : null;

    // Builds write under obj what some of the project's own conditions look for.
    private IEnumerable<string> Asked(ITaskItem[] items, InputsNote inputs) => Paths(items).Where(path => !OwnFolder.Has(inputs, path));

    private XamlTask? XamlTask() => XamlTaskPath is { Length: > 0 }
        ? new(Full(XamlTaskPath), XamlTaskValues.Where(static item => item.GetMetadata(Value).Length > 0).ToImmutableDictionary(static item => item.ItemSpec, static item => item.GetMetadata(Value)),
            XamlTaskFiles.GroupBy(static item => item.GetMetadata(Parameter)).ToImmutableDictionary(static list => list.Key, list => list.Select(item => Full(item.ItemSpec)).ToImmutableArray()))
        : null;

    private static bool IsCSharp(string path) => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

    private IEnumerable<string> Paths(IEnumerable<ITaskItem> files) => Paths(files.Select(static file => file.ItemSpec));

    private IEnumerable<string> Paths(IEnumerable<string> paths) => paths.Select(Full).Distinct();

    // MSBuild keeps the current folder at the project's.
    private string Full(string path) => Path.GetFullPath(path, Path.GetFullPath(ProjectDirectory));

    private string? Known(string? path) => path is { Length: > 0 } ? Full(path) : null;
}
