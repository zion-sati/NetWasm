// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Tests.Files;

public sealed class SourceRefresherTests : IDisposable
{
    private readonly TestFolder _folder = new();
    private readonly World _world = new();
    private readonly string _file;
    private readonly ProjectSources _loaded;

    public SourceRefresherTests()
    {
        _file = Write("one", 0);
        File.SetLastWriteTimeUtc(_folder.Write("b.cs", "// b"), World.Start.UtcDateTime);
        var project = _folder.Load(_folder.Arguments("a.cs", "b.cs"));
        // Their states are not known yet, so all are read once.
        _loaded = Refresh(new(project, project.Sources.SyntaxTrees.ToImmutableDictionary(static tree => tree.FilePath, static _ => new SourceState(default, IsYoung: true))));
        Assert.Same(project, _loaded.Project);
        Assert.Equal(2, _world.Reads);
        _world.Reads = 0;
    }

    public void Dispose() => _folder.Dispose();

    // The seconds are those since the start of the test's clock.
    private string Write(string text, double seconds)
    {
        var file = _folder.Write("a.cs", "// " + text);
        File.SetLastWriteTimeUtc(file, World.Start.UtcDateTime.AddSeconds(seconds));
        return file;
    }

    private ProjectSources Refresh(ProjectSources sources) => new SourceRefresher(_world, _world, _world, _world).Refresh(sources, _world.Stopped.Token);

    private static string Text(ProjectSources sources) => sources.Project.Sources.SyntaxTrees.First().ToString();

    [Fact]
    public void WithoutAChangeNothingIsRead()
    {
        _world.Seconds = 10;
        var old = Refresh(_loaded);
        _world.Reads = 0;

        Assert.Same(old, Refresh(old));
        Assert.Equal(0, _world.Reads);
    }

    [Fact]
    public void ReadsOnlyWhatWasWritten()
    {
        _world.Seconds = 10;
        var old = Refresh(_loaded);
        _world.Reads = 0;
        Write("two", 7);

        var now = Refresh(old);

        Assert.Equal("// two", Text(now));
        Assert.Equal(1, _world.Reads);
        Assert.False(now.States[_file].IsYoung);
        Assert.Same(old.Project.Sources.SyntaxTrees.Last(), now.Project.Sources.SyntaxTrees.Last());
        Assert.Same(now, Refresh(now));
    }

    // Saved again within one step of the file system's clock.
    [Fact]
    public void SeesASecondSaveWithTheSameTimeAndSize()
    {
        _world.Seconds = 5;
        Write("two", 5);
        var two = Refresh(_loaded);
        Write("six", 5);

        var six = Refresh(two);

        Assert.True(two.States[_file].IsYoung);
        Assert.Equal(("// two", "// six"), (Text(two), Text(six)));
        // Nobody can write it with that time any more.
        _world.Seconds = 7;
        Assert.False(Refresh(six).States[_file].IsYoung);
        Assert.Same(six.Project, Refresh(six).Project);
    }

    [Fact]
    public void ATimeInTheFutureIsNeverOld()
    {
        Write("two", 1000);

        Assert.True(Refresh(_loaded).States[_file].IsYoung);
    }

    [Fact]
    public void AFileWithTheSameTextIsNoEdit()
    {
        Write("one", 9);
        _world.Seconds = 20;

        var now = Refresh(_loaded);

        Assert.Same(_loaded.Project, now.Project);
        Assert.Equal(World.Start.UtcDateTime.AddSeconds(9), now.States[_file].File.Written);
    }

    // The symbols have the checksum of the bytes.
    [Fact]
    public void AnotherEncodingIsAnEdit()
    {
        File.WriteAllText(_file, "// one", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        Assert.NotSame(_loaded.Project, Refresh(_loaded).Project);
    }

    [Fact]
    public void ReadsAgainWhatWasWrittenMeanwhile()
    {
        Write("", 3);
        _world.AfterRead = () => Write("whole", 4);

        Assert.Equal("// whole", Text(Refresh(_loaded)));
        Assert.Equal(1, _world.Pauses);
    }

    [Fact]
    public void WaitsForAFileThatIsGoneForAMoment()
    {
        File.Delete(_file);
        _world.AfterPause = () =>
        {
            if (_world.Pauses == 50) Write("two", 3);
        };

        Assert.Equal("// two", Text(Refresh(_loaded)));
    }

    [Fact]
    public void WaitsForAFileThatIsGoneWhenItIsRead()
    {
        Write("two", 3);
        _world.BeforeRead = () => File.Delete(_file);
        _world.AfterPause = () => Write("three", 4);

        Assert.Equal("// three", Text(Refresh(_loaded)));
    }

    [Fact]
    public void ReadsAgainWhatIsGoneAfterIt()
    {
        Write("two", 3);
        _world.AfterRead = () => File.Delete(_file);
        _world.AfterPause = () => Write("three", 4);

        Assert.Equal("// three", Text(Refresh(_loaded)));
    }

    [Fact]
    public void AFileThatStaysGoneIsNoneOfTheProjectsAnyMore()
    {
        _world.Seconds = 10;
        var old = Refresh(_loaded);
        File.Delete(_file);

        Assert.Equal($"{_file} is gone.", Assert.Throws<OtherSourcesException>(() => Refresh(old)).Message);
        Assert.Equal(50, _world.Pauses);
        var without = old with { States = old.States.Clear(), Gone = [_file] };
        Assert.Same(without, Refresh(without));
        Write("again", 5);
        Assert.Equal($"{_file} is there again.", Assert.Throws<OtherSourcesException>(() => Refresh(without)).Message);
    }

    [Fact]
    public async Task EndsWhenItIsStopped()
    {
        await _world.Stopped.CancelAsync();
        File.Delete(_file);

        Assert.Throws<OperationCanceledException>(() => Refresh(_loaded));
    }

    private sealed class World : TimeProvider, IFileStateReader, ISourceReplacer, IPauser
    {
        public static readonly DateTimeOffset Start = new(2026, 1, 2, 3, 4, 0, TimeSpan.Zero);

        private readonly FileStateReader _files = new();
        private readonly SourceReplacer _sources = new(new SourceTextReader());
        private readonly Pauser _pauser = new();

        public double Seconds { get; set; }
        public int Reads { get; set; }
        public int Pauses { get; private set; }
        public Action? BeforeRead { get; set; }
        public Action? AfterRead { get; set; }
        public Action? AfterPause { get; set; }
        public CancellationTokenSource Stopped { get; } = new();

        public override DateTimeOffset GetUtcNow() => Start.AddSeconds(Seconds);

        public FileState? Read(string path) => _files.Read(path);

        public LoadedProject Replace(LoadedProject project, IReadOnlySet<string> paths)
        {
            Reads += paths.Count;
            BeforeRead?.Invoke();
            BeforeRead = null;
            var read = _sources.Replace(project, paths);
            AfterRead?.Invoke();
            AfterRead = null;
            return read;
        }

        public void Pause(TimeSpan time, CancellationToken cancellationToken)
        {
            _pauser.Pause(TimeSpan.Zero, cancellationToken);
            Pauses++;
            AfterPause?.Invoke();
        }
    }
}
