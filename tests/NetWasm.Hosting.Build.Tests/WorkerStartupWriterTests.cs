// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class WorkerStartupWriterTests
{
    private static readonly WorkerClientEntryRequest Request =
        new("/js", "app.worker.mjs", new('1', 64), new('2', 64), "/app.worker-client.mjs", "/app.worker-client.d.mts", [new("Add", ["i32", "i32"], "i32", null)]);

    [Fact]
    public void AWorkerStartsWithTheBuildItWasWrittenWithOrTheLatest()
    {
        var writer = new WorkerStartupWriter(new Named("pinned"), new Named("latest"));

        Assert.Equal("pinned", writer.Write(Request).Value);
        Assert.Equal("latest", writer.Write(Request with { OpensLatestBuild = true }).Value);
    }

    // The statement stands before the worker, whose first failure the page would miss while it waits.
    [Fact]
    public void AHotReloadBuildsWorkerReadsItsBuildBeforeItIsMade()
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "app.worker-client.mjs");

        new WorkerEntryWriter().WriteClient(Request with
        {
            OutputPath = output,
            DeclarationPath = Path.Combine(directory.Path, "app.worker-client.d.mts"),
            OpensLatestBuild = true,
        });

        var source = File.ReadAllText(output);
        var reads = source.IndexOf(
            "  const startup = await fetch(new URL(\"./startup.json\", import.meta.url), { cache: \"no-store\" }).then(response => response.json());",
            StringComparison.Ordinal);
        Assert.InRange(reads, 0, source.IndexOf("new Worker(", StringComparison.Ordinal));
        Assert.Contains("    startup: startup,", source, StringComparison.Ordinal);
        Assert.DoesNotContain("1111", source, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        var named = new Named("a writer");
        Assert.Throws<ArgumentNullException>("pinned", () => new WorkerStartupWriter(null!, named));
        Assert.Throws<ArgumentNullException>("latest", () => new WorkerStartupWriter(named, null!));
        IWorkerStartupWriter[] writers = [new WorkerStartupWriter(named, named), new PinnedWorkerStartupWriter(), new LatestWorkerStartupWriter()];
        Assert.All(writers, writer => Assert.Throws<ArgumentNullException>("request", () => writer.Write(null!)));
    }

    private sealed class Named(string name) : IWorkerStartupWriter
    {
        public WorkerStartup Write(WorkerClientEntryRequest request) => new("", name);
    }
}
