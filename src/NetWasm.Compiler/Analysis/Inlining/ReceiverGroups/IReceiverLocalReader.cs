// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;

internal interface IReceiverLocalReader
{
    // The local whose address a value type's instance call takes as its receiver, or null.
    int? Read(StackSlotProducers producers, int call);
}
