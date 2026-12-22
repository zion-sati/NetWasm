// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmFunctionSignatureReaderTests
{
    private readonly WasmFunctionSignatureReader _reader = new();

    [Fact]
    public void AModuleWithoutTypesHasNoSignatures()
    {
        var module = Module([], []);

        Assert.Empty(_reader.Read(module, WasmMergeModule.Parse(new WasmMergeInput("core module", module)).Types));
    }

    [Fact]
    public void ReadsEachTypesParametersAndResultsInOrder()
    {
        var module = Module([([I32], []), ([I32], [I32]), ([], [I32, I64])], []);

        var signatures = _reader.Read(module, WasmMergeModule.Parse(new WasmMergeInput("core module", module)).Types);

        Assert.Equal(3, signatures.Length);
        Assert.Equal([new WasmValueType(I32)], signatures[0].Parameters);
        Assert.Empty(signatures[0].Results);
        Assert.Equal([new WasmValueType(I32)], signatures[1].Parameters);
        Assert.Equal([new WasmValueType(I32)], signatures[1].Results);
        Assert.Empty(signatures[2].Parameters);
        Assert.Equal([new WasmValueType(I32), new WasmValueType(I64)], signatures[2].Results);
    }

    // A typed reference is a byte and its heap type: a type index here, and below zero an abstract heap type.
    [Fact]
    public void ReadsTypedReferencesWithTheirHeapTypes()
    {
        byte[] module = [0x60, 0x01, 0x63, 0x05, 0x01, 0x64, 0x70];

        var signatures = _reader.Read(module, [new WasmMergeRange(0, module.Length)]);

        var signature = Assert.Single(signatures);
        Assert.Equal([new WasmValueType(0x63, 5)], signature.Parameters);
        Assert.Equal([new WasmValueType(0x64, -16)], signature.Results);
    }
}
