// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ScalarPromotion;

internal interface IPromotableLocalFinder
{
    // The locals of a method whose address a reachable instruction takes and whose value a register can hold, by index.
    Dictionary<int, CliTypeIdentity> Find(StructuredMethod method);
}
