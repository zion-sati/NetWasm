// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// What the edits a running program takes changed since the base, the last module that was made whole: its build, the functions
/// and the static data that differ, in index and address order, and the function that readies the runtime with that data in place of
/// the base's, or null where the base's does.
/// </summary>
internal sealed record BaseModuleChanges(string Base, ImmutableArray<int> Functions, ImmutableArray<DataRange> Data,
    int? StateInitializer);
