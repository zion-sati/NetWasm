// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.HotReload;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Hosting.Build.Tests.HotReload;

public sealed class LoadPatchServerFinderTests : IDisposable
{
    private const string Session = """{"token":"a","port":5080,"pid":7,"loadPatches":true}""";
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("netwasm-load-patch-server-");

    private string SiteMap => Path.Combine(_directory.FullName, "site.json");

    public void Dispose() => _directory.Delete(recursive: true);

    [Theory]
    [InlineData(Session, true)]
    [InlineData("""{"token":"a","port":5080,"pid":8,"loadPatches":true}""", false)]
    [InlineData("""{"token":"a","port":5080,"pid":7,"loadPatches":false}""", false)]
    [InlineData("""{"token":"a","error":"the development server cannot listen"}""", false)]
    [InlineData("""{"token":""", false)]
    [InlineData("null", false)]
    [InlineData(null, false)]
    public void OnlyARunningServerThatSaysItHoldsRequestsServes(string? state, bool serves)
    {
        if (state is not null) File.WriteAllText(SiteMap + ".server.json", state);

        Assert.Equal(serves, new LoadPatchServerFinder(new DevelopmentServerReader(new Processes(7))).Serves(SiteMap));
    }

    [Fact]
    public void ARequestForAWholeModuleKeepsEachBuildWhole()
    {
        File.WriteAllText(SiteMap + ".server.json", Session);
        File.WriteAllText(SiteMap + ".whole", "App.wasm");

        Assert.False(new LoadPatchServerFinder(new DevelopmentServerReader(new Processes(7))).Serves(SiteMap));
    }

    [Fact]
    public void AProcessRunsUntilItEnds()
    {
        var processes = new RunningProcessFinder(new ProcessExitReader());

        Assert.True(processes.IsRunning(System.Environment.ProcessId));
        Assert.False(processes.IsRunning(int.MaxValue));
        Assert.Throws<ArgumentNullException>("exits", static () => new RunningProcessFinder(null!));
    }

    // The ID of a server that was killed can be another user's process by now, which Windows does not show.
    [Fact]
    public void AProcessTheSystemDoesNotShowIsNoServer()
    {
        Assert.False(new RunningProcessFinder(new Hidden(new System.ComponentModel.Win32Exception(5))).IsRunning(7));
        Assert.False(new RunningProcessFinder(new Hidden(new InvalidOperationException())).IsRunning(7));
        Assert.Throws<NotSupportedException>(static () => new RunningProcessFinder(new Hidden(new NotSupportedException())).IsRunning(7));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheTaskGivesTheAnswerForItsSite(bool serves)
    {
        var servers = new Servers(serves);
        var task = new NetWasmFindLoadPatchServerTask(servers) { SiteMapPath = "site.json" };

        Assert.True(task.Execute());

        Assert.Equal(serves, task.Serves);
        Assert.Equal("site.json", servers.Asked);
    }

    [Fact]
    public void TheTaskOfABuildReadsTheFilesOfTheServer()
    {
        var task = new NetWasmFindLoadPatchServerTask { SiteMapPath = SiteMap };

        Assert.True(task.Execute());

        Assert.False(task.Serves);
        Assert.Throws<ArgumentNullException>(static () => new NetWasmFindLoadPatchServerTask(null!));
    }

    private sealed class Hidden(Exception refusal) : IProcessExitReader
    {
        public bool HasExited(int processId) => throw refusal;
    }

    private sealed class Processes(int running) : IRunningProcessFinder
    {
        public bool IsRunning(int processId) => processId == running;
    }

    private sealed class Servers(bool serves) : ILoadPatchServerFinder
    {
        public string? Asked { get; private set; }

        public bool Serves(string siteMapPath)
        {
            Asked = siteMapPath;
            return serves;
        }
    }
}
