// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;
using System.Linq;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.JavaScript;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Hosting.Build.Tests;

public sealed class NetWasmWriteStartupFilesTaskTests
{
    [Fact]
    public void ThePageReadsTheHostsFiles()
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "startup.json");
        var engine = new RecordingBuildEngine();
        Assert.True(new NetWasmWriteStartupFilesTask
        {
            BuildEngine = engine,
            OutputPath = output,
            PublishedFiles = [File("App.wasm", "application", "aa"), File("interop.json", "interop", "bb"), File("App.wasm.type-symbols", "type-symbols", "cc")],
        }.Execute());
        Assert.Empty(engine.Errors);
        Assert.Equal("""[{"name":"App.wasm","kind":"program","sha256":"aa"},{"name":"App.wasm.type-symbols","kind":"type-names","sha256":"cc"}]""",
            System.IO.File.ReadAllText(output));
    }

    [Fact]
    public void AFileWithoutItsDigestFailsTheBuild()
    {
        var engine = new RecordingBuildEngine();
        Assert.False(new NetWasmWriteStartupFilesTask
        {
            BuildEngine = engine,
            OutputPath = "startup.json",
            PublishedFiles = [File("App.wasm", "application", "")],
        }.Execute());
        Assert.StartsWith("NWSDK135: ", Assert.Single(engine.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        Assert.Throws<ArgumentNullException>("files", () => new NetWasmWriteStartupFilesTask(null!, new HostFileJsonWriter()));
        Assert.Throws<ArgumentNullException>("writer", () => new NetWasmWriteStartupFilesTask(new PageHostFileSelector(), null!));
        Assert.Throws<ArgumentNullException>("files", () => new HostFileJsonWriter().Write(null!));
    }

    private static TaskItem File(string name, string role, string digest)
    {
        var item = new TaskItem(name);
        item.SetMetadata("RelativePath", name);
        item.SetMetadata("Role", role);
        item.SetMetadata("Sha256", digest);
        item.SetMetadata("Size", "1");
        return item;
    }
}
