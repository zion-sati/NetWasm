// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.ModuleEncoding;

/// <summary>A function type as a module's type section holds it.</summary>
internal static class WasmFunctionTypeBytes
{
    private const byte FunctionType = 0x60;

    public static byte[] Encode(WasmFunctionType type, WasmTargetLayout target)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(target);
        if (type.Parameters.Contains(CliValueKind.Void))
            throw new ArgumentOutOfRangeException(nameof(type), type, "Void is not a Wasm value type.");
        if (type.Result == CliValueKind.Void && !type.MoreResults.IsEmpty || type.MoreResults.Contains(CliValueKind.Void))
            throw new ArgumentOutOfRangeException(nameof(type), type, "A function's results are Wasm value types.");
        var results = type.Results;
        var bytes = new ArrayBufferWriter<byte>(type.Parameters.Length + results.Length + 3);
        bytes.Write([FunctionType]);
        Count(bytes, type.Parameters.Length);
        foreach (var parameter in type.Parameters) bytes.Write([(byte)WasmValueTypes.FromCli(parameter, target)]);
        Count(bytes, results.Length);
        foreach (var result in results) bytes.Write([(byte)WasmValueTypes.FromCli(result, target)]);
        return bytes.WrittenSpan.ToArray();
    }

    // The engines allow 1,000 parameters or results.
    private static void Count(ArrayBufferWriter<byte> bytes, int count)
    {
        for (; count >= 0x80; count >>= 7) bytes.Write([(byte)(count & 0x7F | 0x80)]);
        bytes.Write([(byte)count]);
    }
}
