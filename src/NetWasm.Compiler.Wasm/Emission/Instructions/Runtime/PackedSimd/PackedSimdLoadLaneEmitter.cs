// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

internal sealed class PackedSimdLoadLaneEmitter(IPackedSimdLaneChecker lanes, IPackedSimdLaneMasker masker) : IPackedSimdShapeEmitter
{
    private readonly IPackedSimdLaneChecker _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));
    private readonly IPackedSimdLaneMasker _masker = masker ?? throw new ArgumentNullException(nameof(masker));

    public void Emit(PackedSimdLowering lowering, IWasmInstructionWriter code)
    {
        var request = lowering.Request;
        _lanes.Check(lowering, code, 2);
        PackedSimdCode.Get(code, PackedSimdCode.Argument(request, 0));
        PackedSimdCode.Load(code, lowering.LaneBytes);
        PackedSimdCode.Simd(code, PackedSimdCode.Splat(lowering.LaneBytes, floating: false));
        PackedSimdCode.Get(code, PackedSimdCode.Argument(request, 1));
        _masker.Mask(lowering, code, 2);
        PackedSimdCode.Simd(code, V128BitSelect);
    }
}
