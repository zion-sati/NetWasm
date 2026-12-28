// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.FastEdits.Builds;

namespace NetWasm.FastEdits.Tests.Builds;

public sealed class SiteMapReaderTests : IDisposable
{
    private readonly TestFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    // As NetWasmWriteSiteMapTask writes it.
    [InlineData("""{ "version": 1, "files": { "index.html": "/app/index.html", "browser/App.wasm": "/app/bin/App.wasm" } }""", new[] { "index.html", "browser/App.wasm" })]
    [InlineData("""{ "version": 1 }""", new string[0])]
    [InlineData("null", new string[0])]
    public void FindsTheAddresses(string map, string[] addresses) => Assert.Equal(addresses, new SiteMapReader().Read(_folder.Write("site.json", map)));

    [Fact]
    public void AMapThatIsBrokenHasNone() => Assert.Throws<JsonException>(() => new SiteMapReader().Read(_folder.Write("site.json", "{")));

    [Fact]
    public void NeedsAPath() => Assert.Throws<ArgumentException>("path", static () => new SiteMapReader().Read(""));
}
