// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.UnusedImports;

namespace NetWasm.Compiler.Wasm.Tests.UnusedImports;

public sealed class ImportFeatureReaderTests
{
    [Theory]
    [InlineData(RuntimeAbi.RuntimeHandleGet, NetWasmRuntimeFeatureIds.StrongHandles)]
    [InlineData(RuntimeAbi.RuntimeHandleNew, NetWasmRuntimeFeatureIds.StrongHandles)]
    [InlineData(RuntimeAbi.RuntimeHandleRelease, null)]
    [InlineData(RuntimeAbi.RuntimeFramesUnwind, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(RuntimeAbi.RuntimeValueFrameEnter, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(RuntimeAbi.RuntimeValueFrameEnterMapped, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(RuntimeAbi.RuntimeValueFrameLeave, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(RuntimeAbi.RuntimeValueFrameLeaveMapped, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(RuntimeAbi.RuntimeInitialize, null)]
    public void OnlyTheRuntimesOwnFunctionsBelongToAFeature(string name, string? feature)
    {
        var type = WasmFunctionType.Create(CliValueKind.Void);
        ImmutableArray<WasmFunctionImport> imports = [new("host", name, type), new(RuntimeAbi.RuntimeModule, name, type)];

        var features = new ImportFeatureReader().Read(imports);

        Assert.Equal(2, features.Length);
        Assert.Null(features[0]);
        Assert.Equal(feature, features[1]);
    }
}
