// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A compiled body's numbers as this compile gives them, or why the method must be compiled again.</summary>
internal readonly record struct UnitRenumbering(UnitCodeNumbers? Numbers, UnitRenumberingFailure Failure)
{
    public static UnitRenumbering Of(UnitCodeNumbers numbers) => new(numbers, default);

    public static UnitRenumbering Failed(UnitRenumberingFailure failure) => new(null, failure);
}

internal enum UnitRenumberingFailure
{
    // What had one number now has two.
    Split,
    // The body holds a number that none of the method's answers gave it.
    Unanswered,
    // Numbers emission had ordered are in another order, or no longer adjacent or equal.
    Reordered,
}
