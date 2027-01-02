// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

// The working folder is the whole process's.
[Collection(nameof(AwayListenerTests))]
[CollectionDefinition(nameof(AwayListenerTests), DisableParallelization = true)]
public sealed class AwayListenerTests : IDisposable
{
    private readonly World _world = new();
    private readonly string _before = Environment.CurrentDirectory;
    private readonly string _root = WorkingFolders.NameOf(Directory.CreateTempSubdirectory("netwasm-away-").FullName);

    public AwayListenerTests()
    {
        Directory.CreateDirectory(Project);
        Directory.CreateDirectory(Away);
        Environment.CurrentDirectory = Project;
    }

    private string Project => Path.Combine(_root, "project");

    private string Away => Path.Combine(_root, "away");

    public void Dispose()
    {
        Environment.CurrentDirectory = _before;
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void WaitsElsewhereAndComesBack()
    {
        using (var listener = new AwayListenerFactory(_world, Away).Create("name"))
        {
            Assert.Same(Stream.Null, listener.Accept(TimeSpan.FromSeconds(3)));
            Assert.Equal(Project, Environment.CurrentDirectory);

            _world.Fails = true;
            Assert.Throws<IOException>(() => listener.Accept(TimeSpan.FromSeconds(3)));
            Assert.Equal(Project, Environment.CurrentDirectory);
        }

        Assert.Equal(["create name", $"accept 3 in {Away}", $"accept 3 in {Away}", "dispose"], _world.Did);
    }

    [Fact]
    public void AProjectThatWasRenamedMeanwhileEndsIt()
    {
        using var listener = new AwayListenerFactory(_world, Away).Create("name");
        _world.During = () => Directory.Move(Project, Project + "2");

        Assert.Throws<DirectoryNotFoundException>(() => listener.Accept(TimeSpan.Zero));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("listeners", () => new AwayListenerFactory(null!, Away));
        Assert.Throws<ArgumentNullException>("folder", () => new AwayListenerFactory(_world, null!));
        Assert.Throws<ArgumentNullException>("listener", () => new AwayListener(null!, Away));
        Assert.Throws<ArgumentNullException>("folder", () => new AwayListener(_world, null!));
    }

    private sealed class World : IConnectionListenerFactory, IConnectionListener
    {
        public List<string> Did { get; } = [];

        public bool Fails { get; set; }

        public Action During { get; set; } = static () => { };

        public IConnectionListener Create(string name)
        {
            Did.Add("create " + name);
            return this;
        }

        public Stream? Accept(TimeSpan limit)
        {
            Did.Add($"accept {limit.TotalSeconds} in {Environment.CurrentDirectory}");
            During();
            return Fails ? throw new IOException() : Stream.Null;
        }

        public void Dispose() => Did.Add("dispose");
    }
}
