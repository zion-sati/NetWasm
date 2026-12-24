// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel;

// The members each core namespace holds, for the interfaces a world imports and for those it exports.
public sealed record WitCoreBindingInventory(
    ImmutableDictionary<string, ImmutableHashSet<string>> Imports,
    ImmutableDictionary<string, ImmutableHashSet<string>> Exports);
