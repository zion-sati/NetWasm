// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.WasmToolsCache;

namespace NetWasm.Compiler.ComponentModel.Tests.WasmToolsCache;

public sealed class CachingWasmToolsTests
{
    private static readonly WasmToolsCacheKey Key = new("k", "path", null);
    private readonly List<string> _calls = [];

    private CachingWasmTools Create(WasmToolsCacheKey? key, ToolResult? cached) =>
        new(new Tools(_calls), new Keys(_calls, key), new Lookup(_calls, cached), new RecordingStore(_calls));

    [Fact]
    public void ACommandThatIsNotCachedRunsTheToolWithoutAskingTheCache()
    {
        var result = Create(null, null).Run("validate", "m.wasm");

        Assert.Equal(new ToolResult(0, "ran validate m.wasm", ""), result);
        Assert.Equal(["key", "run validate m.wasm"], _calls);
    }

    [Fact]
    public void AKeptResultIsReturnedWithoutRunningTheTool()
    {
        var cached = new ToolResult(0, "kept", "");

        var result = Create(Key, cached).Run("parse", "a.wat");

        Assert.Same(cached, result);
        Assert.Equal(["key", "find k"], _calls);
    }

    [Fact]
    public void ACommandNotKeptRunsTheToolAndKeepsItsResult()
    {
        var result = Create(Key, null).Run("parse", "a.wat");

        Assert.Equal(new ToolResult(0, "ran parse a.wat", ""), result);
        Assert.Equal(["key", "find k", "run parse a.wat", "store k"], _calls);
    }

    [Fact]
    public void RejectsMissingArguments() =>
        Assert.Throws<ArgumentNullException>(() => Create(Key, null).Run(null!));

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var tools = new Tools(_calls);
        var keys = new Keys(_calls, null);
        var lookup = new Lookup(_calls, null);
        var store = new RecordingStore(_calls);

        Assert.Throws<ArgumentNullException>(() => new CachingWasmTools(null!, keys, lookup, store));
        Assert.Throws<ArgumentNullException>(() => new CachingWasmTools(tools, null!, lookup, store));
        Assert.Throws<ArgumentNullException>(() => new CachingWasmTools(tools, keys, null!, store));
        Assert.Throws<ArgumentNullException>(() => new CachingWasmTools(tools, keys, lookup, null!));
    }

    private sealed class Tools(List<string> calls) : IWasmTools
    {
        public ToolResult Run(params IEnumerable<string> arguments)
        {
            var text = string.Join(' ', arguments);
            calls.Add($"run {text}");
            return new ToolResult(0, $"ran {text}", "");
        }
    }

    private sealed class Keys(List<string> calls, WasmToolsCacheKey? key) : IWasmToolsCacheKeyBuilder
    {
        public WasmToolsCacheKey? Build(ImmutableArray<string> arguments)
        {
            calls.Add("key");
            return key;
        }
    }

    private sealed class Lookup(List<string> calls, ToolResult? cached) : IWasmToolsCacheLookup
    {
        public ToolResult? Find(WasmToolsCacheKey key)
        {
            calls.Add($"find {key.Key}");
            return cached;
        }
    }

    private sealed class RecordingStore(List<string> calls) : IWasmToolsCacheStore
    {
        public void Store(WasmToolsCacheKey key, ToolResult result) => calls.Add($"store {key.Key}");
    }
}

public sealed class CachingWasmToolsFactoryTests : CacheDirectoryTests
{
    [Fact]
    public void ComposesACacheThatRunsAPureCommandOnceForTheSameInputs()
    {
        var wit = Input("package.wit.wasm", "wit");
        var tools = new CountingTools();
        var command = new ExternalToolCommand("node", ["run-wasm-tools.mjs"]);

        var first = CachingWasmToolsFactory.Create(tools, command, CacheDirectory).Run("component", "wit", wit, "--json");
        var second = CachingWasmToolsFactory.Create(tools, command, CacheDirectory).Run("component", "wit", wit, "--json");

        Assert.Equal(1, tools.Calls);
        Assert.Equal(first, second);
        Assert.Single(Directory.GetFiles(CacheDirectory, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void ComposesACacheThatIsHeldToTheCapacityItIsGiven()
    {
        var wit = Input("package.wit.wasm", "wit");
        var tools = new CountingTools();
        var command = new ExternalToolCommand("node", ["run-wasm-tools.mjs"]);
        var cache = CachingWasmToolsFactory.Create(tools, command, CacheDirectory, capacity: 1);

        cache.Run("component", "embed", wit, "--world", "a", "--dummy", "-t");
        cache.Run("component", "embed", wit, "--world", "b", "--dummy", "-t");

        Assert.True(Directory.GetFiles(CacheDirectory, "*", SearchOption.AllDirectories).Length <= 1);
    }

    [Fact]
    public void TheDefaultCapacityIsTwoHundredFiftySixMebibytes() =>
        Assert.Equal(256L * 1024 * 1024, CachingWasmToolsFactory.DefaultCapacity);

    [Fact]
    public void ThereIsNoDefaultDirectoryWithoutLocalApplicationData()
    {
        Assert.Null(CachingWasmToolsFactory.DirectoryUnder(null));
        Assert.Null(CachingWasmToolsFactory.DirectoryUnder(" "));
        Assert.Equal(Path.Combine("data", "NetWasm", "wasm-tools-cache"), CachingWasmToolsFactory.DirectoryUnder("data"));
    }

    [Fact]
    public void TheDefaultDirectoryIsUnderTheUsersLocalApplicationData() =>
        Assert.EndsWith(Path.Combine("NetWasm", "wasm-tools-cache"), CachingWasmToolsFactory.DefaultDirectory());

    [Fact]
    public void RejectsMissingCollaboratorsAndAnInvalidDirectoryOrCapacity()
    {
        var tools = new CountingTools();
        var command = new ExternalToolCommand("node", []);

        Assert.Throws<ArgumentNullException>(() => CachingWasmToolsFactory.Create(null!, command, CacheDirectory));
        Assert.Throws<ArgumentNullException>(() => CachingWasmToolsFactory.Create(tools, null!, CacheDirectory));
        Assert.Throws<ArgumentException>(() => CachingWasmToolsFactory.Create(tools, command, " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => CachingWasmToolsFactory.Create(tools, command, CacheDirectory, 0));
    }

    private sealed class CountingTools : IWasmTools
    {
        public int Calls { get; private set; }

        public ToolResult Run(params IEnumerable<string> arguments)
        {
            Calls++;
            return new ToolResult(0, "out", "");
        }
    }
}
