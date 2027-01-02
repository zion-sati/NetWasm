// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal sealed class FunctionBodyReader : IFunctionBodyReader
{
    public ImmutableArray<ReadOnlyMemory<byte>> Read(byte[] application)
    {
        ArgumentNullException.ThrowIfNull(application);
        return [.. WasmMergeModule.Parse(new WasmMergeInput("application", application)).Bodies
            .Select(body => (ReadOnlyMemory<byte>)application.AsMemory(body.Start, body.Length))];
    }
}
