// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class HostStartWriterTests
{
    [Theory]
    [InlineData(4, "initializeExport: \"cm32p2_initialize\"")]
    [InlineData(8, "initializeExport: \"cm64p2_initialize\"")]
    public void ALibraryNamesItsInitializeExportAndItsEventLoop(int referenceSize, string initialize)
    {
        var writer = new LibraryHostStartWriter();
        var request = Request(referenceSize);
        Assert.Equal($"{initialize},\n  createEvents: createProgramEvents", writer.Write(request));
        Assert.Equal([new HostHelper("host-program-events.mjs", "createProgramEvents")], writer.FindHelpers(request));
        var without = request with { Interop = request.Interop with { WithoutEventLoop = true } };
        Assert.Equal(initialize, writer.Write(without));
        Assert.Empty(writer.FindHelpers(without));
    }

    [Fact]
    public void OnlyALibraryWithAnEventLoopImportsIt()
    {
        var request = Request(4);
        var writer = new HostProgramWriterFactory(new HostWasiFunctionWriter(), HostCallees.Create()).Create(request.Interop, "./js");
        const string import = "import { createProgramEvents } from \"./js/host-program-events.mjs\";";
        Assert.Contains(import, writer.Write(request), StringComparison.Ordinal);
        Assert.DoesNotContain("createProgramEvents", writer.Write(request with { Command = new(false) }), StringComparison.Ordinal);
        Assert.DoesNotContain("createProgramEvents",
            writer.Write(request with { Interop = request.Interop with { WithoutEventLoop = true } }), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(4, "startArgument: 0")]
    [InlineData(8, "startArgument: 0n")]
    public void ACommandGivesRunAnAddressItIgnores(int referenceSize, string expected)
    {
        var writer = new CommandHostStartWriter(new Named("other"));
        Assert.Equal(expected, writer.Write(Request(referenceSize) with { Command = new(false) }));
        Assert.Equal("other", writer.Write(Request(referenceSize)));
        Assert.Empty(((IHostStartWriter)new Named("other")).FindHelpers(Request(referenceSize)));
    }

    [Fact]
    public void TheFactoryStartsACommandWithItsArgument()
    {
        var request = Request(4);
        var writer = new HostProgramWriterFactory(new HostWasiFunctionWriter(), HostCallees.Create()).Create(request.Interop, "./js");
        Assert.Contains("  initializeExport: \"cm32p2_initialize\",\n", writer.Write(request), StringComparison.Ordinal);
        var command = writer.Write(request with { Command = new(false) });
        Assert.Contains("  startArgument: 0,\n", command, StringComparison.Ordinal);
        Assert.DoesNotContain("initializeExport", command, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyAnAsynchronousMainMakesACommandWait()
    {
        Assert.True((Request(4) with { Command = new(true) }).Waits);
        Assert.False((Request(4) with { Command = new(false) }).Waits);
        Assert.False(Request(4).Waits);
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        Assert.Throws<ArgumentNullException>("others", () => new CommandHostStartWriter(null!));
        Assert.Throws<ArgumentNullException>("request", () => new CommandHostStartWriter(new Named("other")).Write(null!));
        Assert.Throws<ArgumentNullException>("request", () => new LibraryHostStartWriter().Write(null!));
        Assert.Throws<ArgumentNullException>("request", () => new LibraryHostStartWriter().FindHelpers(null!));
        Assert.Throws<ArgumentNullException>("request", () => new CommandHostStartWriter(new Named("other")).FindHelpers(null!));
    }

    private static JavaScriptHostRequest Request(int referenceSize) => new(
        new HostInteropManifest(2, "wasm32", new(0, 1, 0), new(referenceSize, 4, 8, 4, 8, 0, referenceSize), [], []), [], "the-id");

    private sealed class Named(string text) : IHostStartWriter
    {
        public string Write(JavaScriptHostRequest request) => text;
    }
}
