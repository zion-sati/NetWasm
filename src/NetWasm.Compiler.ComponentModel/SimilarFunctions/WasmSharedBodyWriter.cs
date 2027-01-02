// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// The first copy's body: a value that differs is read from its parameter, a callee that differs is called through the
// table, and the locals after the parameters make room for the added ones. A call through the table takes its slot after
// the arguments, where the call itself stood, so nothing else moves.
public sealed class WasmSharedBodyWriter : IWasmSharedBodyWriter
{
    public byte[] Write(byte[] coreModule, WasmSharedFunction merged, IReadOnlyList<uint> functionTypes, uint table)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(merged);
        ArgumentNullException.ThrowIfNull(functionTypes);
        var copy = merged.Copied.Copies[0];
        var instructions = new List<WasmBodyInstruction>();
        WasmBodyInstructionReader.Read(coreModule, copy.Body, instructions);
        var edits = new List<WasmBodyEdit>();
        var place = 0;
        foreach (var (offset, next, opcode) in instructions)
        {
            byte[]? replacement = null;
            if (opcode is >= WasmSharedFunctionCode.LocalGet and <= WasmSharedFunctionCode.LocalTee)
            {
                var at = offset + 1;
                var local = WasmMergeRead.Unsigned(coreModule, ref at);
                if (local >= merged.ParameterCount) replacement = Local(opcode, local + (uint)merged.AddedParameterCount);
            }
            else if (place < copy.Places.Count && copy.Places[place].Offset == offset)
            {
                replacement = Value(merged, copy, place++, functionTypes, table);
            }
            if (replacement is not null) edits.Add(new(offset, next - offset, replacement));
        }
        return WasmBodyEditor.Apply(coreModule, copy.Body, edits);
    }

    // The code that takes a place's value from where the copy put it; null where the body keeps it.
    private static byte[]? Value(
        WasmSharedFunction merged, WasmFunctionCopy copy, int place, IReadOnlyList<uint> functionTypes, uint table)
    {
        var (source, index) = merged.Values[place];
        if (source == WasmPlaceSource.Body) return null;
        var slot = (uint)merged.ParameterCount;
        if (source == WasmPlaceSource.Parameter)
            return Local(WasmSharedFunctionCode.LocalGet, slot + (uint)(merged.AddedParameterCount - merged.Constants.Count + index));
        var call = new WasmMergeSink(16);
        call.Write(Local(WasmSharedFunctionCode.LocalGet, slot));
        if (index > 0)
        {
            call.Byte(WasmSharedFunctionCode.I32Const);
            call.Signed((uint)index);
            call.Byte(WasmSharedFunctionCode.I32Add);
        }
        call.Byte(WasmSharedFunctionCode.CallIndirect);
        call.Unsigned(functionTypes[(int)copy.Places[place].Value]);
        call.Unsigned(table);
        return call.ToArray();
    }

    private static byte[] Local(byte opcode, uint local)
    {
        var access = new WasmMergeSink(16);
        access.Byte(opcode);
        access.Unsigned(local);
        return access.ToArray();
    }
}
