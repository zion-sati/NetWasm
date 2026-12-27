// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;

namespace NetWasm.FastEdits.Outlines;

/// <summary>
/// An assembly by names, so that two of them can be compared: the numbers of its metadata differ after nearly every edit.
/// </summary>
/// <param name="Definitions">
/// All that the assembly defines, in its order: types, members, parameters, generic parameters and resources, with their
/// attributes, constants and layout.
/// </param>
/// <param name="Methods">By their names, which tell overloads apart.</param>
/// <param name="Tokens">The metadata tokens of its types, fields and methods, by their names.</param>
internal sealed record AssemblyOutline(
    ImmutableArray<string> Definitions,
    FrozenDictionary<string, MethodOutline> Methods,
    FrozenDictionary<string, int> Tokens);
