// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission;

// The rectangular array allocators check a shape as CoreCLR's AllocateArrayEx does, dimension by dimension, and when
// they return null they write into the shape's first length which check failed: 0 out of memory, 1 a negative length,
// 2 a lower bound whose last index passes int.MaxValue.
internal interface IRectangularArrayFailureEmitter
{
    // Reads the failure at the address shapeAddress leaves on the stack and throws kinds[failure]. A caller that can
    // never meet a failure may name another failure's exception for it.
    void Emit(
        IWasmInstructionWriter code,
        Action shapeAddress,
        IReadOnlyList<ManagedExceptionKind> kinds,
        OptionalFunctionIndex throwFunctionIndex);
}
