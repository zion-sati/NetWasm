// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.Numbering;

/// <summary>
/// A running program's stack-trace symbols: the name of each, by its ID; the methods' own, by definition and, for an instance
/// of a generic method, by canonical name; and those the lines of a method take, by the method's own.
/// </summary>
public sealed record StackTraceNumbers(
    ImmutableDictionary<int, string> Names,
    ImmutableDictionary<EntityKey, int> Methods,
    ImmutableDictionary<string, int> Instances,
    ImmutableDictionary<int, EditedMethodSymbols> Lines);
