// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.ImplicitThrows;

internal interface IImplicitThrowFolder
{
    // Folds the failed checks' throws of every function into one block per exception kind and appends, past every
    // other function, the throw function of each kind folded: the module's last functions.
    void Fold(List<WasmFunctionDefinition> functions, int importedFunctionCount, OptionalFunctionIndex throwFunction);
}
