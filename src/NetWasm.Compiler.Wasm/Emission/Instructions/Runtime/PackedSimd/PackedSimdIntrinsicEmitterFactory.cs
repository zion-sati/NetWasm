// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

internal static class PackedSimdIntrinsicEmitterFactory
{
    public static PackedSimdIntrinsicEmitter Create(IImplicitExceptionEmitter exceptions)
    {
        var lanes = new PackedSimdLaneChecker(exceptions);
        var selector = new PackedSimdLaneSelector();
        var masker = new PackedSimdLaneMasker();
        return new PackedSimdIntrinsicEmitter(new Dictionary<PackedSimdShape, IPackedSimdShapeEmitter>
        {
            [PackedSimdShape.Simple] = new PackedSimdOperandsEmitter(memory: false),
            [PackedSimdShape.Memory] = new PackedSimdOperandsEmitter(memory: true),
            [PackedSimdShape.ExtractLane] = new PackedSimdExtractLaneEmitter(lanes, selector),
            [PackedSimdShape.ReplaceLane] = new PackedSimdReplaceLaneEmitter(lanes, masker),
            [PackedSimdShape.LoadLane] = new PackedSimdLoadLaneEmitter(lanes, masker),
            [PackedSimdShape.StoreLane] = new PackedSimdStoreLaneEmitter(lanes, selector),
            [PackedSimdShape.Shuffle] = new PackedSimdShuffleEmitter(new PackedSimdShuffleIndexChecker(exceptions)),
        });
    }
}
