// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Snapshots;

namespace NetWasm.Compiler.ComponentModel.Browser.Plans;

// The browser compiler asks for no startup snapshot (BrowserOptimizationSettingsResolver), so its link plan, which has
// no wasm-ctor-eval, has nothing to evaluate.
internal sealed class BrowserLinkStartupSnapshotSkip : IStartupSnapshotEvaluator
{
    public void Evaluate(string modulePath, ComponentTarget target, bool keepNames, bool relaxedSimd)
    {
    }
}
