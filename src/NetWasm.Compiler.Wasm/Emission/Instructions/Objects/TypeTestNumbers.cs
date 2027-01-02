// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

/// <summary>
/// The type ids a type test asks for: those of the types it matches, then, where the target has any, the first and last of the
/// target's subtypes, then those of the shared arrays (SharedArrayShapes).
/// </summary>
internal sealed class TypeTestNumbers(ImmutableArray<ProgramNumber> ids, int matches, int shared)
{
    public ImmutableArray<ProgramNumber> Ids { get; } = ids;

    public int Matches { get; } = matches;

    // Where the shared arrays' ids start.
    public int Shared { get; } = shared;

    public bool HasInterval => Shared != Matches;
}
