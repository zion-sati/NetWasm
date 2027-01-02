// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitNumberPlacer
{
    // Where a function's body holds the constants emission made of the program's numbers. Emission recorded how many integer
    // constants it wrote, which must be the body's.
    ImmutableArray<UnitNumberPlace> Place(byte[] body, EmittedNumbers numbers);
}
