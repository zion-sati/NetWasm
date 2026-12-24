// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification;

// Which exceptions the method's proofs say the instruction cannot throw.
internal interface IRuledOutExceptionReader
{
    RuledOutExceptions Read(InstructionEmissionRequest request);
}
