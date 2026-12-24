// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal interface IAddressedLocalTracer
{
    // The local whose address is in `slot` of the consumer's entry stack: an ldloca behind native-int conversions and
    // constant offsets, directly or through a temporary stored at or after `first`; null for anything else.
    AddressedLocal? Trace(StackSlotProducers producers, int first, int consumer, int slot);
}
