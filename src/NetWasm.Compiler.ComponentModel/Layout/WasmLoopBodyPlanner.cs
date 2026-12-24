// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Layout;

public sealed class WasmLoopBodyPlanner : IWasmLoopBodyPlanner
{
    // The longest back-edge test, in bytes before its br_if, copied into both arms of a loop's last if: half a fetch
    // line. A test that decides the next iteration compares a few locals and constants, an f64 constant taking 9
    // bytes; a longer tail is loop work that wasm-opt sank into the test, which copying would only duplicate.
    public const int MaxCopiedTestBytes = 32;

    public WasmLoopBodyPlan Plan(
        byte[] coreModule,
        IReadOnlyList<WasmBodyInstruction> instructions,
        WasmFunctionSignature signature,
        IReadOnlyList<WasmFunctionSignature> types)
    {
        ArgumentNullException.ThrowIfNull(coreModule);
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(types);
        return new WasmLoopBodyWalk(coreModule, types, WasmTrapTargets.Of(instructions)).Plan(instructions, signature);
    }
}
