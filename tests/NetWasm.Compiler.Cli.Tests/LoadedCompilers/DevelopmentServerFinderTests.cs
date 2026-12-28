// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class DevelopmentServerFinderTests : IRunningProcessReader, IDisposable
{
    private readonly string _path = Path.GetTempFileName();
    // Its rights may be others, so nothing is known but that it runs.
    private RunningProcess? _server = new(7, null, null);

    [Fact]
    public void AServerRunsWhileItsProcessDoes()
    {
        File.WriteAllText(_path, """{"token":"t","port":1,"pid":7,"loadPatches":true}""");
        Assert.True(Runs());

        // One that was killed leaves its file.
        _server = null;
        Assert.False(Runs());
    }

    [Theory]
    [InlineData("{\"pid\":0}")]
    [InlineData("null")]
    [InlineData("{\"pid\":")]
    public void NonsenseNamesNoServer(string content)
    {
        File.WriteAllText(_path, content);

        Assert.False(Runs());
    }

    [Fact]
    public void WithoutItsFileThereIsNone()
    {
        File.Delete(_path);

        Assert.False(Runs());
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("processes", () => new DevelopmentServerFinder(null!));
        Assert.Throws<ArgumentNullException>("serverPath", () => new DevelopmentServerFinder(this).Runs(null!));
    }

    RunningProcess? IRunningProcessReader.Read(int id)
    {
        Assert.Equal(7, id);
        return _server;
    }

    public void Dispose() => File.Delete(_path);

    private bool Runs() => new DevelopmentServerFinder(this).Runs(_path);
}
