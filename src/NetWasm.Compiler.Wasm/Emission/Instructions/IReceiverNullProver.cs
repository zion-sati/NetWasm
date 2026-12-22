// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions;

internal interface IReceiverNullProver
{
    // Whether analysis proved the object reference the instruction dereferences
    // non-null, so its null check can go: an earlier access already checked it,
    // newobj produced it, or it is the this of a constructor that only newobj and
    // chained constructors call.
    bool Proves(InstructionEmissionRequest request);
}
