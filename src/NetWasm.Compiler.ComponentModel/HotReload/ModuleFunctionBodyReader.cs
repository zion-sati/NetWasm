// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

public sealed class ModuleFunctionBodyReader : IModuleFunctionBodyReader
{
    public ReadOnlyMemory<byte> Read(byte[] application, int position)
    {
        ArgumentNullException.ThrowIfNull(application);
        var body = WasmMergeModule.Parse(new WasmMergeInput("application", application)).Bodies[position];
        return application.AsMemory(body.Start, body.Length);
    }
}
