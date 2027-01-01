// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface IAllocatorSelector
{
    // The archives to link, for a program that itself defines these functions.
    ImmutableArray<(string Library, string Path)> Select(
        ImmutableArray<(string Library, string Path)> archives, ImmutableHashSet<string> programFunctions);
}
