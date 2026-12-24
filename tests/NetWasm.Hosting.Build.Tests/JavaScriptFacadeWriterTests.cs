// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class JavaScriptFacadeWriterTests
{
    [Fact]
    public void WritesTheSameFacadeSetForEveryProject()
    {
        using var directory = TemporaryDirectory.Create();
        var facades = Path.Combine(directory.Path, "facades");
        Directory.CreateDirectory(facades);
        File.WriteAllText(Path.Combine(facades, "stale.mjs"), "export {};\n");
        File.WriteAllText(Path.Combine(facades, "notes.txt"), "kept");

        new JavaScriptFacadeWriter().Write(facades, Path.Combine(directory.Path, "hosting"));

        Assert.Equal(
            ["filesystem", "http", "manifest-validator", "page", "worker", "worker-client"],
            Directory.EnumerateFiles(facades, "*.mjs").Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal));
        Assert.True(File.Exists(Path.Combine(facades, "notes.txt")));
        var page = File.ReadAllText(Path.Combine(facades, "page.mjs"));
        Assert.Contains("export { createPageSession } from \"file://", page, StringComparison.Ordinal);
        Assert.Contains("/hosting/page-session-root.mjs\";", page, StringComparison.Ordinal);
        Assert.Contains("export { createWasiPlatform } from \"file://", page, StringComparison.Ordinal);
        Assert.Contains("/hosting/wasi-platform.mjs\";", page, StringComparison.Ordinal);
        Assert.DoesNotContain("wasi-filesystem", page, StringComparison.Ordinal);
        var filesystem = File.ReadAllText(Path.Combine(facades, "filesystem.mjs"));
        Assert.Contains("export { createWasiFilesystem } from", filesystem, StringComparison.Ordinal);
    }
}
