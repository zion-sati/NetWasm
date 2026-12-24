// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Reads the instructions of a filter body's blocks, each block once; a clause without a filter body has none.
internal interface IFilterBodyReader
{
    IEnumerable<CilInstruction> Read(StructuredMethod method, StructuredSequence? body);
}
