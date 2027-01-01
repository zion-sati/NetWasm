// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>What an edit changes in a module: bodies by their position among its defined functions, and what follows its own functions and data.</summary>
public sealed record ModulePatch(IReadOnlyDictionary<int, byte[]> Bodies)
{
    public ImmutableArray<AppendedModuleFunction> Functions { get; init; } = [];

    // The encoded types that calls in those functions name and the module lacks. They follow its own.
    public ImmutableArray<byte[]> CallTypes { get; init; } = [];

    public ImmutableArray<DataSegment> Data { get; init; } = [];
}
