// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.Optimization;

/// <summary>The assemblies whose methods a patch may replace while the program runs; none but in a hot-reload build.</summary>
public sealed record PatchableAssemblies(ImmutableHashSet<string> Names)
{
    public static PatchableAssemblies None { get; } = new(ImmutableHashSet<string>.Empty);
}
