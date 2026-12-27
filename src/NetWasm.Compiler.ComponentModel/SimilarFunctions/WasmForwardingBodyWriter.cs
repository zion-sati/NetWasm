// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public sealed class WasmForwardingBodyWriter : IWasmForwardingBodyWriter
{
    public byte[] Write(byte[] coreModule, WasmSharedFunction merged, WasmFunctionCopy copy, uint? slot, uint sharedFunction)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(merged);
        ArgumentNullException.ThrowIfNull(copy);
        var body = new WasmMergeSink();
        body.Unsigned(0);
        for (var parameter = 0u; parameter < merged.ParameterCount; parameter++)
        {
            body.Byte(WasmSharedFunctionCode.LocalGet);
            body.Unsigned(parameter);
        }
        if (slot is { } first)
        {
            body.Byte(WasmSharedFunctionCode.I32Const);
            body.Signed(first);
        }
        foreach (var constant in merged.Constants)
        {
            var place = copy.Places[constant];
            body.Write(coreModule.AsSpan(place.Offset, place.Next - place.Offset));
        }
        body.Byte(WasmSharedFunctionCode.Call);
        body.Unsigned(sharedFunction);
        body.Byte(WasmSharedFunctionCode.End);
        return body.ToArray();
    }
}
