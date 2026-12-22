// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal interface IAggregateSsaStateSolver
{
    AggregateSsaStates Solve(AggregateSsaGraph graph, AggregateSsaInputs inputs, AggregateSsaValues values);
}
