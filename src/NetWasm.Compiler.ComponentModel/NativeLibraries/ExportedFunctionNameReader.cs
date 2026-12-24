// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.NativeLibraries;

public sealed class ExportedFunctionNameReader : IExportedFunctionNameReader
{
    public ImmutableHashSet<string> Read(byte[] coreModule)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        return WasmMergeModule.Parse(new("program", coreModule)).Exports
            .Where(static export => export.Kind == WasmMergeModule.FunctionKind)
            .Select(static export => export.Name)
            .ToImmutableHashSet(StringComparer.Ordinal);
    }
}
