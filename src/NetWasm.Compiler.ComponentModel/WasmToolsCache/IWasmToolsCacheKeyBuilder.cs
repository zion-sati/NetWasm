// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

internal interface IWasmToolsCacheKeyBuilder
{
    // The key of the command, or null when it is not cached: not a pure command, or it names a directory.
    WasmToolsCacheKey? Build(ImmutableArray<string> arguments);
}
