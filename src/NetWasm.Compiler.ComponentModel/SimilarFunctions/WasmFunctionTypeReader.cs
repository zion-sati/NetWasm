// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public sealed class WasmFunctionTypeReader : IWasmFunctionTypeReader
{
    private const byte TableKind = 1;

    public WasmFunctionTypes Read(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule));
        var imported = parsed.ImportsOfKind[WasmMergeModule.FunctionKind];
        return new(
            [.. imported.Select(import => parsed.Imports[import].Type), .. parsed.Functions],
            imported.Count,
            [.. parsed.Types.Select(type => ParameterCount(coreModule, type))],
            (uint)(parsed.ImportsOfKind[TableKind].Count + parsed.Tables.Count));
    }

    private static int ParameterCount(byte[] coreModule, WasmMergeRange type)
    {
        var at = type.Start + 1;
        return (int)WasmMergeRead.Unsigned(coreModule, ref at);
    }
}
