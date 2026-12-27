// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Tests.Rewriting;

public sealed class XamlTaskRunnerTests : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    // Has Avalonia's names. It writes down what it is given, and adds a byte to what it copies.
    private const string TaskSource = """
        using System; using System.IO; using System.Linq; using System.Threading; using Microsoft.Build.Framework;
        namespace Avalonia.Build.Tasks;
        public sealed class CompileAvaloniaXamlTask : ITask
        {
            private static int _runs;
            public IBuildEngine BuildEngine { get; set; }
            public ITaskHost HostObject { get; set; }
            public ITaskItem AssemblyFile { get; set; }
            public ITaskItem[] References { get; set; }
            public string ProjectDirectory { get; set; }
            public bool CreateSourceInfo { get; set; }
            public bool Execute()
            {
                if (Interlocked.Increment(ref _runs) != 1) throw new InvalidOperationException("two at once");
                try
                {
                    while (File.Exists(Path.Combine(ProjectDirectory, "wait"))) { File.WriteAllText(Path.Combine(ProjectDirectory, "started"), ""); Thread.Sleep(5); }
                    if (File.Exists(Path.Combine(ProjectDirectory, "fail")))
                    {
                        BuildEngine.LogErrorEvent(new BuildErrorEventArgs("", "", "App.axaml", 3, 7, 0, 0, "no such type", "", ""));
                        return false;
                    }
                    var output = AssemblyFile.GetMetadata("AvaloniaCompileOutput");
                    File.WriteAllLines(Path.Combine(ProjectDirectory, "given"), new[] { AssemblyFile.ItemSpec, output, CreateSourceInfo.ToString() }.Concat(References.Select(one => one.ItemSpec)));
                    foreach (var extension in new[] { ".dll", ".pdb" })
                        File.WriteAllBytes(Path.ChangeExtension(output, extension), File.ReadAllBytes(Path.ChangeExtension(AssemblyFile.ItemSpec, extension)).Append((byte)9).ToArray());
                    return true;
                }
                finally { Interlocked.Decrement(ref _runs); }
            }
        }
        """;

    private static readonly EmittedAssembly Source = new([1, 2], [3], []);

    private readonly TestFolder _folder = new();
    private readonly EditBuild _build;
    private readonly XamlTask _task;
    private readonly XamlTaskRunner _runner;
    private int _loads;

    public XamlTaskRunnerTests()
    {
        _build = new(Directory.CreateDirectory(Path.Combine(_folder.Root, "edits")).FullName, ImmutableDictionary<string, FileState>.Empty, "App",
            new("", [], "", ImmutableDictionary<string, string>.Empty), new("", "", "", "", "", null, null, "", "", ""));
        _task = Task(_folder.WriteLibrary("task/Avalonia.Build.Tasks.dll", TaskSource));
        _runner = new(new AssemblyFolderWriter(), files =>
        {
            _loads++;
            return new AnalyzerAssemblyLoader(Path.Combine(TestFolder.CompilerFolder, "../.."), new AnalyzerFileFinder(files));
        });
    }

    public void Dispose() => _folder.Dispose();

    private XamlTask Task(string file) => new(file, ImmutableDictionary<string, string>.Empty.Add("ProjectDirectory", _folder.Root).Add("CreateSourceInfo", "true"),
        ImmutableDictionary<string, ImmutableArray<string>>.Empty.Add("References", ["/one.dll", "/two.dll"]));

    private EmittedAssembly Run(CancellationToken? stop = null) => _runner.Run(_build, _task, Source, stop ?? TestContext.Current.CancellationToken);

    private string PathOf(string name) => Path.Combine(_folder.Root, name);

    [Fact]
    public void GivesTheTaskWhatTheBuildGaveIt()
    {
        var output = Run();

        Assert.Equal([1, 2, 9], output.Assembly);
        Assert.Equal([3, 9], output.Symbols);
        var given = File.ReadAllLines(PathOf("given"));
        Assert.Equal("App.dll", Path.GetFileName(given[0]));
        Assert.Equal("App.dll", Path.GetFileName(given[1]));
        // Placing an edit clears away what has such a name.
        Assert.False(EditFolderName.Is(Path.GetFileName(Path.GetDirectoryName(given[0])!)));
        Assert.Equal(_build.Folder, Path.GetDirectoryName(Path.GetDirectoryName(given[0])));
        Assert.Equal(["True", "/one.dll", "/two.dll"], given[2..]);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_build.Folder));
    }

    // An item takes %41 for the letter A.
    [Fact]
    public void APathMayLookLikeAnEscapedOne()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder.Root, "50%41", "edits")).FullName;
        var task = _task with { Files = _task.Files.SetItem("References", ["/x/50%41/one.dll"]) };

        Assert.Equal([1, 2, 9], _runner.Run(_build with { Folder = folder, AssemblyName = "A%42" }, task, Source, TestContext.Current.CancellationToken).Assembly);

        var given = File.ReadAllLines(PathOf("given"));
        Assert.All(given[..2], path => Assert.StartsWith(folder + Path.DirectorySeparatorChar, path, StringComparison.Ordinal));
        Assert.All(given[..2], static path => Assert.Equal("A%42.dll", Path.GetFileName(path)));
        Assert.Equal("/x/50%41/one.dll", given[3]);
    }

    [Fact]
    public void LoadsATaskOnce()
    {
        Run();
        Run();
        Assert.Equal(1, _loads);

        _runner.Run(_build, Task(_folder.WriteLibrary("other/Avalonia.Build.Tasks.dll", TaskSource)), Source, TestContext.Current.CancellationToken);
        Assert.Equal(2, _loads);
    }

    [Fact]
    public void ATaskThatFailsEndsFastEdits()
    {
        _folder.Write("fail", "");

        Assert.Equal("Avalonia's step fails: App.axaml(3,7): no such type", Assert.Throws<NoFastEditsException>(() => Run()).Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_build.Folder));
    }

    // An edit does not wait for a check that nobody needs any more. The next check does.
    [Fact]
    public async Task ARunThatNobodyNeedsEndsByItself()
    {
        _folder.Write("wait", "");
        using var stop = new CancellationTokenSource();
        var first = System.Threading.Tasks.Task.Run(() => Run(stop.Token), TestContext.Current.CancellationToken);
        Assert.True(SpinWait.SpinUntil(() => File.Exists(PathOf("started")) || first.IsCompleted, Limit));
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.WaitAsync(Limit, TestContext.Current.CancellationToken));

        var next = System.Threading.Tasks.Task.Run(() => Run(), TestContext.Current.CancellationToken);
        await System.Threading.Tasks.Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.False(next.IsCompleted);
        File.Delete(PathOf("wait"));

        Assert.Equal([1, 2, 9], (await next.WaitAsync(Limit, TestContext.Current.CancellationToken)).Assembly);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_build.Folder));
    }

    [Fact]
    public async Task ARunThatIsStoppedBeforeItsTurnDoesNothing()
    {
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        Assert.ThrowsAny<OperationCanceledException>(() => Run(stop.Token));

        Run();
        Assert.Equal(1, _loads);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var stop = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>("build", () => _runner.Run(null!, _task, Source, stop));
        Assert.Throws<ArgumentNullException>("task", () => _runner.Run(_build, null!, Source, stop));
        Assert.Throws<ArgumentNullException>("source", () => _runner.Run(_build, _task, null!, stop));
    }

    [Fact]
    public void ATaskSeesNoBuild()
    {
        var log = new XamlTaskLog();

        Assert.False(log.ContinueOnError);
        Assert.Equal((0, 0, ""), (log.LineNumberOfTaskNode, log.ColumnNumberOfTaskNode, log.ProjectFileOfTaskNode));
        log.LogWarningEvent(null!);
        log.LogMessageEvent(null!);
        log.LogCustomEvent(null!);
        Assert.Empty(log.Errors);
        Assert.Throws<NotSupportedException>(() => log.BuildProjectFile("", [], null!, null!));
        Assert.Throws<ArgumentNullException>("e", () => log.LogErrorEvent(null!));
    }
}
