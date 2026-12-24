// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions;

internal sealed class ReceiverNullProver : IReceiverNullProver
{
    public bool Proves(InstructionEmissionRequest request) =>
        request.Header.ArrayBoundsProof is { } proof &&
        proof.Describes(request.Header.Instructions, request.Header.Locals, request.Header.LocalSignatureTypes) &&
        proof.ProvesNonNull(request.Instruction.Offset) && proof.Contains(request.Instruction);
}
