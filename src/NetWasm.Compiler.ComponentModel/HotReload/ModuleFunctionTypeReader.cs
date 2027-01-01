// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

public sealed class ModuleFunctionTypeReader : IModuleFunctionTypeReader
{
    public ImmutableArray<ReadOnlyMemory<byte>> Read(byte[] application)
    {
        ArgumentNullException.ThrowIfNull(application);
        return [.. WasmMergeModule.Parse(new WasmMergeInput("application", application)).Types.ConvertAll(type => (ReadOnlyMemory<byte>)application.AsMemory(type.Start, type.Length))];
    }
}
