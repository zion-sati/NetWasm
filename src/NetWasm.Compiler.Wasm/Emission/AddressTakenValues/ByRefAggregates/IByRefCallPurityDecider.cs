// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

internal interface IByRefCallPurityDecider
{
    // Whether a call reads and writes nothing through the addresses of the promoted parameters.
    bool Decide(ManagedByRefAggregatePromotionRequest request, CilInstruction instruction);
}
