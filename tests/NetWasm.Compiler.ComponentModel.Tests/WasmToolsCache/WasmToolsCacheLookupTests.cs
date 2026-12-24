// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.WasmToolsCache;

namespace NetWasm.Compiler.ComponentModel.Tests.WasmToolsCache;

public sealed class WasmToolsCacheLookupTests
{
    private static readonly ToolResult Result = new(0, "out", "");
    private readonly List<string> _calls = [];

    private WasmToolsCacheLookup Create(WasmToolsCacheEntry? entry, bool restores = true) =>
        new(new Reader(_calls, entry), new Restorer(_calls, restores), new Marker(_calls));

    [Fact]
    public void AKeptResultWithNoOutputIsFoundAndItsEntryMarkedAsUsed()
    {
        var found = Create(new WasmToolsCacheEntry(Result, null)).Find(new WasmToolsCacheKey("k", "path", null));

        Assert.Same(Result, found);
        Assert.Equal(["read path", "restore", "mark path"], _calls);
    }

    [Fact]
    public void AKeptResultIsFoundOnceItsOutputIsBackInPlace()
    {
        var found = Create(new WasmToolsCacheEntry(Result, [1])).Find(new WasmToolsCacheKey("k", "path", "out.wasm"));

        Assert.Same(Result, found);
        Assert.Equal(["read path", "restore out.wasm", "mark path"], _calls);
    }

    [Fact]
    public void ACommandWithNothingKeptIsNotFound()
    {
        Assert.Null(Create(null).Find(new WasmToolsCacheKey("k", "path", null)));
        Assert.Equal(["read path"], _calls);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AnEntryWhoseOutputDoesNotMatchTheCommandsIsNotFound(bool commandWritesOutput, bool entryKeptOutput)
    {
        var found = Create(new WasmToolsCacheEntry(Result, entryKeptOutput ? [1] : null))
            .Find(new WasmToolsCacheKey("k", "path", commandWritesOutput ? "out.wasm" : null));

        Assert.Null(found);
        Assert.Equal(["read path"], _calls);
    }

    [Fact]
    public void AnEntryWhoseOutputCannotBePutBackIsNotFoundAndNotMarked()
    {
        var found = Create(new WasmToolsCacheEntry(Result, [1]), restores: false).Find(new WasmToolsCacheKey("k", "path", "out.wasm"));

        Assert.Null(found);
        Assert.Equal(["read path", "restore out.wasm"], _calls);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var reader = new Reader(_calls, null);
        var restorer = new Restorer(_calls, true);
        var marker = new Marker(_calls);

        Assert.Throws<ArgumentNullException>(() => new WasmToolsCacheLookup(null!, restorer, marker));
        Assert.Throws<ArgumentNullException>(() => new WasmToolsCacheLookup(reader, null!, marker));
        Assert.Throws<ArgumentNullException>(() => new WasmToolsCacheLookup(reader, restorer, null!));
    }

    private sealed class Reader(List<string> calls, WasmToolsCacheEntry? entry) : IWasmToolsCacheEntryReader
    {
        public WasmToolsCacheEntry? Read(string path)
        {
            calls.Add($"read {path}");
            return entry;
        }
    }

    private sealed class Restorer(List<string> calls, bool restores) : IWasmToolsCacheOutputRestorer
    {
        public bool Restore(string? outputPath, byte[]? output)
        {
            calls.Add(outputPath is null ? "restore" : $"restore {outputPath}");
            return restores;
        }
    }

    private sealed class Marker(List<string> calls) : IWasmToolsCacheUseMarker
    {
        public void Mark(string path) => calls.Add($"mark {path}");
    }
}

public sealed class WasmToolsCacheStoreTests
{
    private readonly List<string> _calls = [];

    private WasmToolsCacheStore Create(bool writes = true) => new(new Writer(_calls, writes), new Trimmer(_calls));

    [Fact]
    public void ASuccessIsKeptUnderItsEntryWithTheOutputFileAndTheDirectoryTrimmed()
    {
        Create().Store(new WasmToolsCacheKey("k", "path", "out.wasm"), new ToolResult(0, "out", ""));

        Assert.Equal(["write path out.wasm", "trim"], _calls);
    }

    [Fact]
    public void AFailureIsNotKept()
    {
        Create().Store(new WasmToolsCacheKey("k", "path", null), new ToolResult(1, "", "error"));

        Assert.Empty(_calls);
    }

    [Fact]
    public void AnEntryThatCouldNotBeWrittenTrimsNothing()
    {
        Create(writes: false).Store(new WasmToolsCacheKey("k", "path", null), new ToolResult(0, "", ""));

        Assert.Equal(["write path "], _calls);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new WasmToolsCacheStore(null!, new Trimmer(_calls)));
        Assert.Throws<ArgumentNullException>(() => new WasmToolsCacheStore(new Writer(_calls, true), null!));
    }

    private sealed class Writer(List<string> calls, bool writes) : IWasmToolsCacheEntryWriter
    {
        public bool Write(string path, ToolResult result, string? outputPath)
        {
            calls.Add($"write {path} {outputPath}");
            return writes;
        }
    }

    private sealed class Trimmer(List<string> calls) : IWasmToolsCacheTrimmer
    {
        public void Trim() => calls.Add("trim");
    }
}
