// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IEmptyFunctionClassifier
{
    // Whether the function returns at once. It may declare locals: a managed method's body has some for its emission.
    bool IsEmpty(WasmFunctionDefinition function);
}
