// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.Layout;

public sealed class WasmFunctionSignatureReader : IWasmFunctionSignatureReader
{
    public WasmFunctionSignature[] Read(byte[] coreModule, IReadOnlyList<WasmMergeRange> types)
    {
        var signatures = new WasmFunctionSignature[types.Count];
        for (var index = 0; index < signatures.Length; index++) signatures[index] = Signature(coreModule, types[index]);
        return signatures;
    }

    private static WasmFunctionSignature Signature(byte[] coreModule, WasmMergeRange type)
    {
        var at = type.Start + 1;
        var parameters = ValueTypes(coreModule, ref at);
        var results = ValueTypes(coreModule, ref at);
        return new(parameters, results);
    }

    private static WasmValueType[] ValueTypes(byte[] coreModule, ref int at)
    {
        var types = new WasmValueType[WasmMergeRead.Unsigned(coreModule, ref at)];
        for (var index = 0; index < types.Length; index++) types[index] = WasmValueType.Read(coreModule, ref at);
        return types;
    }
}
