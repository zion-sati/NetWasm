// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;

internal interface IReceiverAddressedLocalFinder
{
    // The locals whose address the body takes only as a receiver or in place, by the calls that receive it.
    ImmutableDictionary<int, LocalReceiverCalls> Find(StackSlotProducers producers);
}
