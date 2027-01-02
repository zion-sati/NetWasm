// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.MsBuild;

namespace NetWasm.FastEdits.Tests.MsBuild;

public sealed class NetWasmEndEditsTaskTests : IBuildStarter
{
    private readonly RecordingBuildEngine _engine = new();
    private Func<string> _start = static () => "one";

    string IBuildStarter.Start(string folder, string output)
    {
        Assert.Equal((Path.GetFullPath("obj/edits"), Path.GetFullPath("App.wasm")), (folder, output));
        return _start();
    }

    private NetWasmEndEditsTask Task() => new(this) { BuildEngine = _engine, Folder = "obj/edits", Output = "App.wasm" };

    [Fact]
    public void GivesTheBuildItsIdentity()
    {
        var task = Task();

        Assert.True(task.Execute());

        Assert.Equal("one", task.Identity);
        Assert.Empty(_engine.Errors);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatCannotBeEndedIsAnError(bool denied)
    {
        _start = () => throw (denied ? new UnauthorizedAccessException("denied") : new IOException("denied"));

        Assert.False(Task().Execute());

        Assert.Equal("NWSDK148: Could not end the edits that dotnet watch made since the last build: denied", Assert.Single(_engine.Errors));
    }

    // With the services a build has.
    [Fact]
    public void LeavesTheMarkOfTheBuild()
    {
        using var folder = new TestFolder();
        var task = new NetWasmEndEditsTask { BuildEngine = _engine, Folder = Path.Combine(folder.Root, "edits"), Output = Path.Combine(folder.Root, "App.wasm") };

        Assert.True(task.Execute());

        Assert.True(File.Exists(Path.Combine(folder.Root, "edits", BuildMark.Name(task.Identity))));
        Assert.Throws<ArgumentNullException>("builds", () => new NetWasmEndEditsTask(null!));
    }
}
