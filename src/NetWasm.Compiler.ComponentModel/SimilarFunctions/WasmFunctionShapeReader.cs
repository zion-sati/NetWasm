// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public sealed class WasmFunctionShapeReader : IWasmFunctionShapeReader
{
    public WasmFunctionShape Read(byte[] coreModule, WasmMergeRange body, IReadOnlyList<uint> functionTypes)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(functionTypes);
        var instructions = new List<WasmBodyInstruction>();
        WasmBodyInstructionReader.Read(coreModule, body, instructions);
        var skeleton = new WasmMergeSink(body.Length);
        var places = new List<WasmFunctionPlace>();
        var copied = body.Start;
        foreach (var (offset, next, opcode) in instructions)
        {
            var at = offset + 1;
            long value;
            switch (opcode)
            {
                case WasmSharedFunctionCode.I32Const or WasmSharedFunctionCode.I64Const:
                    value = WasmMergeRead.Signed(coreModule, ref at);
                    break;
                case WasmSharedFunctionCode.F32Const:
                    value = BinaryPrimitives.ReadInt32LittleEndian(coreModule.AsSpan(at));
                    break;
                case WasmSharedFunctionCode.F64Const:
                    value = BinaryPrimitives.ReadInt64LittleEndian(coreModule.AsSpan(at));
                    break;
                case WasmSharedFunctionCode.Call:
                    value = WasmMergeRead.Unsigned(coreModule, ref at);
                    break;
                default:
                    continue;
            }
            skeleton.Write(coreModule.AsSpan(copied, offset + 1 - copied));
            if (opcode == WasmSharedFunctionCode.Call) skeleton.Unsigned(functionTypes[(int)value]);
            copied = next;
            places.Add(new(offset, next, opcode, value));
        }
        skeleton.Write(coreModule.AsSpan(copied, body.Start + body.Length - copied));
        return new(skeleton.ToArray(), places);
    }
}
