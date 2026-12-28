// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.MsBuild;
using NetWasm.Hosting.Build.HotReload;

namespace NetWasm.FastEdits.Tests.MsBuild;

public sealed class NetWasmFindEditServerTaskTests : IDevelopmentServerReader, IDisposable
{
    private readonly TestFolder _folder = new();
    private DevelopmentServerState? _state;

    public void Dispose() => _folder.Dispose();

    DevelopmentServerState? IDevelopmentServerReader.Read(string siteMapPath) => siteMapPath == "site.json" ? _state : null;

    [Theory]
    [InlineData(true, 7, true)]
    [InlineData(false, 7, false)]
    [InlineData(true, 8, false)]
    public void OnlyTheServerOfThisProcessCounts(bool edits, int owner, bool watches)
    {
        _state = new(5, LoadPatches: true, edits, owner);
        var task = new NetWasmFindEditServerTask(this, 7) { SiteMapPath = "site.json" };

        Assert.True(task.Execute());

        Assert.Equal(watches, task.Watches);
    }

    [Fact]
    public void WithoutAServerNobodyWatches()
    {
        var task = new NetWasmFindEditServerTask(this, 7) { SiteMapPath = "site.json" };

        Assert.True(task.Execute());

        Assert.False(task.Watches);
    }

    // As dotnet watch runs it.
    [Fact]
    public void ReadsWhatTheServerWrites()
    {
        var process = Environment.ProcessId;
        _folder.Write("site.json.server.json", $$"""{"token":"a","port":5080,"pid":{{process}},"loadPatches":true,"edits":true,"owner":{{process}}}""");
        var task = new NetWasmFindEditServerTask { SiteMapPath = Path.Combine(_folder.Root, "site.json") };

        Assert.True(task.Execute());

        Assert.True(task.Watches);
        Assert.Throws<ArgumentNullException>("servers", () => new NetWasmFindEditServerTask(null!, 7));
    }
}
