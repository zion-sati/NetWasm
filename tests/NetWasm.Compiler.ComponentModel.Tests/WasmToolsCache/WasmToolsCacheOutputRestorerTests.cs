// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.WasmToolsCache;

namespace NetWasm.Compiler.ComponentModel.Tests.WasmToolsCache;

public sealed class WasmToolsCacheOutputRestorerTests : CacheDirectoryTests
{
    [Fact]
    public void ACommandThatWritesNoOutputHasNothingToPutBack() =>
        Assert.True(new WasmToolsCacheOutputRestorer().Restore(null, null));

    [Fact]
    public void PutsTheOutputBackInItsFile()
    {
        var path = Path.Combine(Root, "out.wasm");

        var restored = new WasmToolsCacheOutputRestorer().Restore(path, [1, 2, 3]);

        Assert.True(restored);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(path));
    }

    [Fact]
    public void ReplacesTheFileThatIsThere()
    {
        var path = Input("out.wasm", "old content that is longer");

        new WasmToolsCacheOutputRestorer().Restore(path, [9]);

        Assert.Equal([9], File.ReadAllBytes(path));
    }

    [Fact]
    public void FailsWhenTheFileCannotBeWritten() =>
        Assert.False(new WasmToolsCacheOutputRestorer().Restore(Path.Combine(Root, "missing", "out.wasm"), [1]));

    [Fact]
    public void FailsWhenTheOutputIsADirectory() =>
        Assert.False(new WasmToolsCacheOutputRestorer().Restore(Root, [1]));
}

public sealed class WasmToolsCacheUseMarkerTests : CacheDirectoryTests
{
    [Fact]
    public void AnEntryMarkedAsUsedWasWrittenNow()
    {
        var path = Input("entry", "x");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-3));

        new WasmToolsCacheUseMarker().Mark(path);

        Assert.True(DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void AnEntryAnotherBuildRemovedIsLeftAlone() =>
        new WasmToolsCacheUseMarker().Mark(Path.Combine(Root, "gone"));
}
