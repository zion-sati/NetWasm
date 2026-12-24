// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

// One PackedSimd call to lower: the instruction it is, in the width the target gives it.
internal sealed record PackedSimdLowering(
    RuntimeIntrinsicEmissionRequest Request,
    PackedSimdInstruction Instruction,
    uint Opcode,
    int LaneBytes,
    bool FlipsSign,
    bool Floating);
