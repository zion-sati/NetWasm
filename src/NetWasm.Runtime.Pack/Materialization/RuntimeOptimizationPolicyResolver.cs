// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Runtime.Pack.Planning;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed class RuntimeOptimizationPolicyResolver : IRuntimeOptimizationPolicyResolver
{
    // The link of the application and the runtime optimizes the merged module, the runtime included, at the level the
    // project chose. So above O0 the runtime alone needs only what that later run cannot do, which every level does:
    // fold addresses into offsets, which needs the first KiB of memory unused, and Emscripten's own passes.
    private const string BeforeMergedOptimization = "-O1";

    private static readonly FrozenDictionary<RuntimeWasmOptimization, RuntimeOptimizationPolicy> Policies =
        new Dictionary<RuntimeWasmOptimization, RuntimeOptimizationPolicy>
        {
            [RuntimeWasmOptimization.None] = new(null, false),
            [RuntimeWasmOptimization.O0] = new("-O0", false),
            [RuntimeWasmOptimization.O1] = new(BeforeMergedOptimization, true),
            [RuntimeWasmOptimization.O2] = new(BeforeMergedOptimization, true),
            [RuntimeWasmOptimization.O3] = new(BeforeMergedOptimization, true),
            [RuntimeWasmOptimization.Os] = new(BeforeMergedOptimization, false),
            [RuntimeWasmOptimization.Oz] = new(BeforeMergedOptimization, false),
        }.ToFrozenDictionary();

    public RuntimeOptimizationPolicy Resolve(RuntimeWasmOptimization optimization) =>
        Policies.TryGetValue(optimization, out var policy)
            ? policy
            : throw new ArgumentOutOfRangeException(nameof(optimization));
}
