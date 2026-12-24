// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;

internal interface IDivRemOperationReader
{
    // Fails before any code is written when the call is not two identical integral operands and a matching two-element result.
    DivRemOperation Read(RuntimeIntrinsicEmissionRequest request);
}
