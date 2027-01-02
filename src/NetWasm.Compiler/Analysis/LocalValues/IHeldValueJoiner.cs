// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.LocalValues;

internal interface IHeldValueJoiner
{
    // What each local holds where two ways meet, from what it holds at the end of each. The classes are named anew, each
    // after its first local.
    ImmutableArray<HeldValue> Join(ImmutableArray<HeldValue> first, ImmutableArray<HeldValue> second);
}
