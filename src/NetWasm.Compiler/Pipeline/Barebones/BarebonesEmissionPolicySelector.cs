// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.Barebones;

// The ordinary choices, without those that need a runtime.
internal sealed class BarebonesEmissionPolicySelector(IEmissionPolicySelector policies) : IEmissionPolicySelector
{
    private readonly IEmissionPolicySelector _policies = policies ?? throw new ArgumentNullException(nameof(policies));

    public WasmEmissionRequest Select(WasmEmissionRequest request, WasmOptimizationSettings settings) =>
        _policies.Select(request, settings) with
        {
            // There is no runtime to report a wrong proof or a bad access to.
            VerifyProofs = false,
            CheckAccesses = false,
            // A check that traps calls no throw function a shared block could call for it.
            FoldImplicitThrows = false,
            DefinesThrowFunction = false,
            // Nothing collects, and the library's own method allocates every object.
            ReferenceWriteBarrier = false,
            InlineObjectAllocation = false,
            // A host may call a callback at once: no runtime starts first.
            ReservesCallbackReadiness = false,
            TestEntries = false,
        };
}
