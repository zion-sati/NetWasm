// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class JavaScriptRuntimeManifestReaderTests
{
    private readonly JavaScriptRuntimeManifestReader _reader = new();

    [Fact]
    public void ReadsEachModulesFiles()
    {
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "runtime.json");
        File.WriteAllText(path, JavaScriptRuntimeTests.Manifest);

        var modules = _reader.Read(path);

        Assert.Equal("netwasm.runtime.page.a1.mjs", modules["page"].File);
        Assert.Equal(["netwasm.runtime.s1.mjs", "netwasm.runtime.worker.b2.mjs"], modules["worker"].Files.ToArray());
        Assert.Equal(["netwasm.runtime.l1.mjs"], modules["page"].LazyFiles.ToArray());
        Assert.Empty(modules["worker"].LazyFiles);
    }

    [Fact]
    public void RejectsAManifestTheBundlerCannotHaveWritten()
    {
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "runtime.json");
        foreach (var invalid in new[]
                 {
                     "[]",
                     // A manifest without lazy files predates them: a deployment from it would miss the chunks.
                     "{\"schemaVersion\":1,\"modules\":{}}",
                     "{\"schemaVersion\":2}",
                     "{\"schemaVersion\":2,\"modules\":{\"Page\":{\"file\":\"netwasm.runtime.a.mjs\",\"files\":[\"netwasm.runtime.a.mjs\"],\"lazyFiles\":[]}}}",
                     "{\"schemaVersion\":2,\"modules\":{\"page\":{\"file\":\"netwasm.runtime.a.mjs\",\"files\":[],\"lazyFiles\":[]}}}",
                     "{\"schemaVersion\":2,\"modules\":{\"page\":{\"file\":\"../a.mjs\",\"files\":[\"../a.mjs\"],\"lazyFiles\":[]}}}",
                     "{\"schemaVersion\":2,\"modules\":{\"page\":{\"file\":\"netwasm.runtime.a.mjs\",\"files\":[1],\"lazyFiles\":[]}}}",
                     "{\"schemaVersion\":2,\"modules\":{\"page\":{\"file\":\"netwasm.runtime.a.mjs\",\"files\":[\"netwasm.runtime.a.mjs\"]}}}",
                     "{\"schemaVersion\":2,\"modules\":{\"page\":{\"file\":\"netwasm.runtime.a.mjs\",\"files\":[\"netwasm.runtime.a.mjs\"],\"lazyFiles\":{}}}}",
                     "{\"schemaVersion\":2,\"modules\":{\"page\":{\"file\":\"netwasm.runtime.a.mjs\",\"files\":[\"netwasm.runtime.a.mjs\"],\"lazyFiles\":[\"../b.mjs\"]}}}",
                     "{\"schemaVersion\":2,\"modules\":{\"page\":{\"file\":\"netwasm.runtime.a.mjs\",\"files\":[\"netwasm.runtime.a.mjs\"],\"lazyFiles\":[\"netwasm.runtime.a.mjs\"]}}}",
                 })
        {
            File.WriteAllText(path, invalid);
            Assert.Throws<InvalidDataException>(() => _reader.Read(path));
        }
    }
}
