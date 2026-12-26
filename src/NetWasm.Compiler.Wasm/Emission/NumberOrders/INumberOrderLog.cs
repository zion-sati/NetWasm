// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

internal interface INumberOrderLog
{
    // Several numbers emission had ordered, in their order.
    void Add(ImmutableArray<ProgramNumber> ordered);
}
