// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class HostStartWriterTests
{
    [Theory]
    [InlineData(4, "initializeExport: \"cm32p2_initialize\"")]
    [InlineData(8, "initializeExport: \"cm64p2_initialize\"")]
    public void ALibraryNamesItsInitializeExport(int referenceSize, string expected) =>
        Assert.Equal(expected, new LibraryHostStartWriter().Write(Request(referenceSize)));

    [Theory]
    [InlineData(4, "startArgument: 0")]
    [InlineData(8, "startArgument: 0n")]
    public void ACommandGivesRunAnAddressItIgnores(int referenceSize, string expected)
    {
        var writer = new CommandHostStartWriter(new Named("other"));
        Assert.Equal(expected, writer.Write(Request(referenceSize) with { Command = new(false) }));
        Assert.Equal("other", writer.Write(Request(referenceSize)));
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
    }

    private static JavaScriptHostRequest Request(int referenceSize) => new(
        new HostInteropManifest(2, "wasm32", new(0, 1, 0), new(referenceSize, 4, 8, 4, 8, 0, referenceSize), [], []), [], "the-id");

    private sealed class Named(string text) : IHostStartWriter
    {
        public string Write(JavaScriptHostRequest request) => text;
    }
}
