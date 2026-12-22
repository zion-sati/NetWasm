// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

internal interface IManagedAggregateProducedValueCounter
{
    // How many values an instruction leaves on the stack: a call, its result unless it returns nothing; a store, a
    // branch, a return and the prefixes, none; every other instruction, one.
    int Count(CilInstruction instruction);
}
