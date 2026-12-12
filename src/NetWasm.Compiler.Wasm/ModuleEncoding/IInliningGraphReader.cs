// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.ModuleEncoding;

internal interface IInliningGraphReader
{
    // Reads which calls among a module's defined functions Binaryen inlines, callees first. Throws
    // InvalidDataException for a body the operand scanner cannot decode.
    InliningGraph Read(IReadOnlyList<WasmFunctionDefinition> functions, int functionImportCount);
}
