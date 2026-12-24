// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;

// One rectangular element address being emitted: its request, the array's type and element type, the local that holds the
// array, and the bounds proof that describes this method, when there is one.
internal sealed record RectangularAddressSite(
    RectangularArrayElementAddressRequest Request,
    CliTypeIdentity ArrayType,
    CliTypeIdentity ElementType,
    int ArrayLocal,
    ArrayBoundsProof? Proof)
{
    public InstructionEmissionRequest Instruction => Request.Instruction;

    public int ArraySlot => Request.ArraySlot;

    public int Rank => ArrayType.ArrayRank;
}
