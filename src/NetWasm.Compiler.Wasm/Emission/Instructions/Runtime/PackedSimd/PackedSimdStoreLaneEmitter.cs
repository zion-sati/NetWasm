// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

internal sealed class PackedSimdStoreLaneEmitter(IPackedSimdLaneChecker lanes, IPackedSimdLaneSelector selector) : IPackedSimdShapeEmitter
{
    private readonly IPackedSimdLaneChecker _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));
    private readonly IPackedSimdLaneSelector _selector = selector ?? throw new ArgumentNullException(nameof(selector));

    public void Emit(PackedSimdLowering lowering, IWasmInstructionWriter code)
    {
        _lanes.Check(lowering, code, 2);
        PackedSimdCode.Get(code, PackedSimdCode.Argument(lowering.Request, 0));
        _selector.Select(lowering, code, 1, 2);
        PackedSimdCode.ExtractFirst(code, lowering.LaneBytes, floating: false, signed: false);
        PackedSimdCode.Store(code, lowering.LaneBytes);
    }
}
