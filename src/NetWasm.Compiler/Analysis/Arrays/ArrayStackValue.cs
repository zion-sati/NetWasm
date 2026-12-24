// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

internal enum ArrayStackValueKind
{
    Unknown,
    // The value a slot holds.
    Slot,
    // The length of the array a slot holds.
    Length,
}

internal readonly record struct ArrayStackValue(ArrayStackValueKind Kind, Slot Slot)
{
    public static ArrayStackValue Unknown => default;
}
