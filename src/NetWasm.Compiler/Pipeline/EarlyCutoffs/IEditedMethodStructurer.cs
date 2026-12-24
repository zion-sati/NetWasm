// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEditedMethodStructurer
{
    // The edited methods structured as a full compile structures them.
    WasmMethodLoweringResult Structure(EditedMethods analyzed, CompilationPreparation preparation, ISymbolFormatter symbols);
}
