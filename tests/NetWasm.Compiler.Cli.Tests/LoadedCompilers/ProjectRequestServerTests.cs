// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class ProjectRequestServerTests
{
    private static readonly LoadedCompilerStart Start = new("name", "note", "server", new("nwc", [], "", "/project"), []);
    private static readonly LoadedCompilerVersions Versions = new("compiler", "command line", "environment");
    private readonly World _world = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ServesTheProjectWhereItIs(bool stays)
    {
        _world.Stays = stays;

        Assert.Equal(stays, Serve());
        Assert.Equal(1, _world.Served);
    }

    // It gives no answer, since the client's project may be a copy of the one that was renamed.
    [Fact]
    public void ServesNothingOnceTheProjectWasRenamed()
    {
        _world.Folder = "/project2";

        Assert.False(Serve());
        Assert.Equal(0, _world.Served);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("folders", () => new ProjectRequestServer(null!, _world));
        Assert.Throws<ArgumentNullException>("requests", () => new ProjectRequestServer(_world, null!));
        Assert.Throws<ArgumentNullException>("start", () => new ProjectRequestServer(_world, _world).Serve(Stream.Null, null!, Versions));
    }

    private bool Serve() => new ProjectRequestServer(_world, _world).Serve(Stream.Null, Start, Versions);

    private sealed class World : IProjectFolderChecker, IRequestServer
    {
        public string Folder { get; set; } = "/project";

        public bool Stays { get; set; } = true;

        public int Served { get; private set; }

        public bool Check(string folder) => folder == Folder;

        public bool Serve(Stream client, LoadedCompilerStart start, LoadedCompilerVersions versions)
        {
            Assert.Equal((Stream.Null, Start, Versions), (client, start, versions));
            Served++;
            return Stays;
        }
    }
}
