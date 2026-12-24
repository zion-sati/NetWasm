// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IExceptionGroupObstacleFinder
{
    // The edited method whose exception groups may not be the last compile's, or null when all are.
    string? Find(EditedMethods analyzed, WasmMethodLoweringResult lowering, UnitStore store);
}
