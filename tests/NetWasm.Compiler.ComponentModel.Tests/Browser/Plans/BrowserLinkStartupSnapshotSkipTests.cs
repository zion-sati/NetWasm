// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Browser.Plans;
using NetWasm.Compiler.ComponentModel.Snapshots;

namespace NetWasm.Compiler.ComponentModel.Tests.Browser.Plans;

public sealed class BrowserLinkStartupSnapshotSkipTests
{
    // Not even the module is read: a path that names no file does nothing.
    [Fact]
    public void LeavesTheModuleAlone() =>
        Assert.IsAssignableFrom<IStartupSnapshotEvaluator>(new BrowserLinkStartupSnapshotSkip())
            .Evaluate("no such module", ComponentTarget.Wasm32Wasi02, keepNames: true, relaxedSimd: false);
}
