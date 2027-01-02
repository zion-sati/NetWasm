// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The virtual methods that an edit gives classes the program has, or takes from them, by name, and the types of the program's objects
/// that may answer calls of such a name in another way since.
/// </summary>
internal sealed record ChangedOverrides(IReadOnlySet<string> Names, ImmutableArray<CliTypeIdentity> Receivers)
{
    public static ChangedOverrides None { get; } = new(ImmutableHashSet<string>.Empty, []);
}
