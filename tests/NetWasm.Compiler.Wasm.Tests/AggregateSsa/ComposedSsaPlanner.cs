// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

// The planner over its real steps, as the compiler's services compose it.
internal static class ComposedSsaPlanner
{
    public static ManagedAggregateSsaPlanner Create() => new(
        new AggregateSsaGraphBuilder(),
        new AggregateSsaStorageSelector(),
        new AggregateSsaInputCollector(),
        new AggregateSsaLivenessFinder(),
        new AggregateSsaValueNumberer(),
        new AggregateSsaStateSolver(),
        new AggregateSsaUsePlanner(),
        new AggregateSsaPhiDrafter(),
        new AggregateSsaPhiSimplifier(),
        new AggregateSsaPlanAssembler(new AggregateSsaEdgeCopyFinder(), new AggregateSsaHeldStoreElider()));
}
