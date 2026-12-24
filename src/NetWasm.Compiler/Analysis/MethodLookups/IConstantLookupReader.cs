// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// Reads a lookup call's arguments but its Type, whose first is in `slot` of the call's entry stack; null where they are
// not the constants a lookup is answered from.
internal interface IConstantLookupReader
{
    ConstantLookup? Read(StackSlotProducers producers, int call, int slot, LookupKind kind, ImmutableArray<LookupArgument> arguments);
}
