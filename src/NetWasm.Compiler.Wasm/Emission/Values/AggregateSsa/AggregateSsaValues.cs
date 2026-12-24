// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

// Every value a lane takes: on entry, at a merge, and after a store or a reload.
internal sealed record AggregateSsaValues(
    ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue> InitialValues,
    ImmutableDictionary<(StructuredBlockId Block, ManagedAggregateSsaLane Lane), ManagedAggregateSsaValue> PhiValues,
    ImmutableDictionary<(int InstructionOffset, ManagedAggregateSsaLane Lane), ManagedAggregateSsaValue> StoreValues,
    ImmutableArray<ManagedAggregateSsaDefinition> Definitions);
