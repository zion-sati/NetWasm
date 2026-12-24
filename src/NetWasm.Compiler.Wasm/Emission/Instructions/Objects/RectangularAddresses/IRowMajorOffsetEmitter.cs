// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;

internal interface IRowMajorOffsetEmitter
{
    // Folds one dimension's index into the row-major element offset: (offset * length + index).
    void Emit(RectangularAddressSite site, RectangularShapeAccess access, int accumulator, int indexLocal, int dimension, IWasmInstructionWriter code);
}
