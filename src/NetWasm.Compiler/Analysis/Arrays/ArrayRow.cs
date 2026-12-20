// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

// The element a reference array slot holds at an index, as the row x[i] that x[i][j] indexes.
internal readonly record struct ArrayRow(Slot Array, Slot? Index, int Offset, bool Constant)
{
    public bool Mentions(Slot slot) => Array == slot || Nullable.Equals(Index, slot);

    // A slot exposed by address can change without a store instruction.
    public bool Exposed(HashSet<Slot> exposed) => exposed.Contains(Array) || Index is { } index && exposed.Contains(index);
}
