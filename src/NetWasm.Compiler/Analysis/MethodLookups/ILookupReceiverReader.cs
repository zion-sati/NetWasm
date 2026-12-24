// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// The type a lookup call's receiver, in `slot` of the call's entry stack, names (typeof(X)); null where it names none, or
// one whose members have no types to answer with.
internal interface ILookupReceiverReader
{
    CliTypeIdentity? Read(StackSlotProducers producers, int call, int slot);
}
