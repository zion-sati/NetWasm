// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IExceptionGetterDispatchEmitter
{
    // The code that replaces the tag in the function's argument with the exception its getter returns, or reports a
    // stop and traps for a kind that stops the program; an argument that is no tag is left as it is.
    void Emit(IWasmInstructionWriter code, IReadOnlyDictionary<int, int> getters);
}
