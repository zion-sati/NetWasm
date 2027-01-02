// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

/// <summary>
/// Orders things by their numbers. This is all emission learns of what numbers are, so a kept method whose numbers moved
/// has the code emission would write as long as each order it asked for is still the same.
/// </summary>
internal interface IProgramNumberOrderer
{
    // From the lowest number. Things with the same number stay in the order given.
    ImmutableArray<OrderedNumber<T>> Order<T>(IEnumerable<T> items, Func<T, ProgramNumber> number);
}
