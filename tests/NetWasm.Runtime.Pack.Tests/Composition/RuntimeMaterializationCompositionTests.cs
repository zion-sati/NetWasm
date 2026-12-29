// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Security.Cryptography;
using NetWasm.Runtime.Pack.Composition;
using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Planning;
using NetWasm.Runtime.Pack.Tests.TestSupport;

namespace NetWasm.Runtime.Pack.Tests.Composition;

public sealed class RuntimeMaterializationCompositionTests
{
    private static readonly RuntimeMaterializationCacheKey Key = new(new string('a', 64));
    private static readonly RuntimeMaterializationCacheSlot Slot = new("wasm32", RuntimeWasmOptimization.Oz);
    private static readonly byte[] Module = [1, 2, 3];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyASharedCacheGivesOneProjectTheRuntimeOfAnother(bool shares)
    {
        using var directory = new TemporaryDirectory();
        var shared = shares ? directory.PathTo("shared") : null;

        RuntimeMaterializationComposition.CreateCacheWriter(shared).Write(
            directory.PathTo("first"), Slot, Key, Module, Convert.ToHexStringLower(SHA256.HashData(Module)));

        var reader = RuntimeMaterializationComposition.CreateCacheReader(shared);
        Assert.Equal(RuntimeMaterializationCacheOutcome.Hit, reader.Read(directory.PathTo("first"), Slot, Key).Outcome);
        Assert.Equal(shares ? RuntimeMaterializationCacheOutcome.Hit : RuntimeMaterializationCacheOutcome.Miss,
            reader.Read(directory.PathTo("second"), Slot, Key).Outcome);
        Assert.Equal(shares, Directory.Exists(directory.PathTo("shared")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComposingTheMaterializersLeavesTheSharedCacheAlone(bool shares)
    {
        using var directory = new TemporaryDirectory();
        var shared = shares ? directory.PathTo("shared") : null;

        Assert.IsType<RuntimeModuleMaterializer>(RuntimeMaterializationComposition.Create(shared));
        Assert.IsType<RuntimeNativeModuleMaterializer>(RuntimeMaterializationComposition.CreateNativeMaterializer(shared));

        Assert.False(Directory.Exists(directory.PathTo("shared")));
    }
}
