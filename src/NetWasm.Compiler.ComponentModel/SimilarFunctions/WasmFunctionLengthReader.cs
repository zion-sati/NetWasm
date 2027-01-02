// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

public sealed class WasmFunctionLengthReader : IWasmFunctionLengthReader
{
    public IReadOnlyList<int?> Read(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        var parsed = WasmMergeModule.Parse(new WasmMergeInput("core module", coreModule));
        return
        [
            .. parsed.ImportsOfKind[WasmMergeModule.FunctionKind].Select(static int? (_) => null),
            .. parsed.Bodies.Select(static int? (body) => body.Length),
        ];
    }
}
