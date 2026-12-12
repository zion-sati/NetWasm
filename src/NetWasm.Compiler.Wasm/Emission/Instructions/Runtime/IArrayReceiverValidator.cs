// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal interface IArrayReceiverValidator
{
    // Throws NullReferenceException when the reference in the local is null, unless analysis proved the reference the
    // intrinsic's call dereferences non-null.
    void Validate(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        int receiverLocal);
}
