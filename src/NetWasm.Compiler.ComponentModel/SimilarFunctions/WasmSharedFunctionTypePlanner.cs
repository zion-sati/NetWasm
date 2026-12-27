// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// A shared function's type is its copies' type with the slot and the constants after the parameters. One the module or an
// earlier shared function has already is used again.
public sealed class WasmSharedFunctionTypePlanner : IWasmSharedFunctionTypePlanner
{
    public WasmSharedFunctionTypes Plan(byte[] coreModule, IReadOnlyList<WasmSharedFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(functions);
        var types = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule)).Types;
        var known = new Dictionary<string, uint>(StringComparer.Ordinal);
        for (var index = 0; index < types.Count; index++)
            known.TryAdd(Convert.ToHexString(coreModule.AsSpan(types[index].Start, types[index].Length)), (uint)index);
        var added = new List<byte[]>();
        var indices = new List<uint>();
        foreach (var function in functions)
        {
            var type = Type(coreModule, types[(int)function.Copied.Type], function);
            var key = Convert.ToHexString(type);
            if (!known.TryGetValue(key, out var index))
            {
                index = (uint)(types.Count + added.Count);
                known.Add(key, index);
                added.Add(type);
            }
            indices.Add(index);
        }
        return new(added, indices);
    }

    private static byte[] Type(byte[] coreModule, WasmMergeRange copied, WasmSharedFunction function)
    {
        var at = copied.Start + 1;
        var count = WasmMergeRead.Unsigned(coreModule, ref at);
        var parameters = at;
        for (var index = 0u; index < count; index++) WasmMergeRead.ValueType(coreModule, ref at);
        var type = new WasmMergeSink();
        type.Byte(WasmSharedFunctionCode.FunctionType);
        type.Unsigned(count + (uint)function.AddedParameterCount);
        type.Write(coreModule.AsSpan(parameters, at - parameters));
        if (function.Callees.Count > 0) type.Byte(WasmSharedFunctionCode.I32);
        foreach (var constant in function.Constants)
            type.Byte(WasmSharedFunctionCode.ValueType(function.Copied.Copies[0].Places[constant].Opcode));
        type.Write(coreModule.AsSpan(at, copied.Start + copied.Length - at));
        return type.ToArray();
    }
}
