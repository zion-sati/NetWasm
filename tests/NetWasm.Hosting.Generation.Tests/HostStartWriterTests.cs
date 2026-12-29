// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class HostStartWriterTests
{
    [Theory]
    [InlineData(4, "initializeExport: \"cm32p2_initialize\"")]
    [InlineData(8, "initializeExport: \"cm64p2_initialize\"")]
    public void ALibraryNamesItsInitializeExportItsEventLoopAndItsCollections(int referenceSize, string initialize)
    {
        var writer = new LibraryHostStartWriter();
        var request = Request(referenceSize);
        var events = new HostHelper("host-program-events.mjs", "createProgramEvents");
        var collection = new HostHelper("host-collection.mjs", "createHostCollection");
        Assert.Equal($"{initialize},\n  createEvents: createProgramEvents,\n  createCollection: createHostCollection", writer.Write(request));
        Assert.Equal([events, collection], writer.FindHelpers(request));
        var neverCollects = request with { NeverCollects = true };
        Assert.Equal($"{initialize},\n  createEvents: createProgramEvents", writer.Write(neverCollects));
        Assert.Equal([events], writer.FindHelpers(neverCollects));
        var withoutEvents = request with { Interop = request.Interop with { WithoutEventLoop = true } };
        Assert.Equal($"{initialize},\n  createCollection: createHostCollection", writer.Write(withoutEvents));
        Assert.Equal([collection], writer.FindHelpers(withoutEvents));
        var neither = withoutEvents with { NeverCollects = true };
        Assert.Equal(initialize, writer.Write(neither));
        Assert.Empty(writer.FindHelpers(neither));
    }

    [Fact]
    public void ACommandHasNeitherAndAnotherWriterNamesNoHelpers()
    {
        Assert.Empty(new CommandHostStartWriter(new LibraryHostStartWriter()).FindHelpers(Request(4) with { Command = new(false) }));
        Assert.Equal(2, new CommandHostStartWriter(new LibraryHostStartWriter()).FindHelpers(Request(4)).Length);
        IHostStartWriter without = new Named("other");
        Assert.Empty(without.FindHelpers(Request(4)));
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
        Assert.Contains("import { createHostCollection } from \"./js/host-collection.mjs\";\n", writer.Write(request), StringComparison.Ordinal);
        Assert.DoesNotContain("Collection", writer.Write(request with { NeverCollects = true }), StringComparison.Ordinal);
        var command = writer.Write(request with { Command = new(false) });
        Assert.Contains("  startArgument: 0,\n", command, StringComparison.Ordinal);
        Assert.DoesNotContain("initializeExport", command, StringComparison.Ordinal);
        Assert.DoesNotContain("Collection", command, StringComparison.Ordinal);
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
