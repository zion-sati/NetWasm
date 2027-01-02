// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IKeptPlanReader
{
    // The kept compile's plans over the definitions of the compile the inputs are of, or none where they cannot be replayed.
    UnitPlans? Read(UnitKeptCompile kept, CompilationInputObservation inputs, IMethodRepository methods, IFieldRepository fields);
}
