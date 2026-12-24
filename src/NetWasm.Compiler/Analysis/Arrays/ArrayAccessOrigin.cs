// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

// Where a value on the evaluation stack came from: a local or argument plus a constant offset, a constant, or a row,
// the element a reference array slot holds at such an index.
internal readonly record struct ArrayAccessOrigin(Slot? Slot, int Offset, bool Constant, ArrayRow? Of = null)
{
    public static ArrayAccessOrigin Unknown => default;

    // A row has neither a slot nor a constant.
    public bool Known => Slot is not null || Constant;
}
