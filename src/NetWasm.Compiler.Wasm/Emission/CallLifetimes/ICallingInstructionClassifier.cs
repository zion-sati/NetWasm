// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes;

// Whether an instruction's Wasm lowering makes a call that returns into the method, so a value live across the
// instruction is live across a call.
internal interface ICallingInstructionClassifier
{
    bool Calls(CilInstruction instruction);
}
