// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification;

// The request that emits an instruction with the checks its proofs removed, each stopping the program if it fails.
internal interface IProofVerificationRequestFactory
{
    InstructionEmissionRequest Create(InstructionEmissionRequest request);
}
