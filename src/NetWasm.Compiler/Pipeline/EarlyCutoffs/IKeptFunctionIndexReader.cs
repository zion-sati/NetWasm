// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IKeptFunctionIndexReader
{
    // Each method's function index in the kept compile's module.
    UnitFunctionIndices Read(UnitKeptCompile kept);
}
