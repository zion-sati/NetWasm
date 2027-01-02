// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Browser.Plans;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;

namespace NetWasm.Compiler.ComponentModel.Tests.Browser.Plans;

public sealed class BrowserLinkSimilarFunctionSkipTests
{
    // Not even the module is read: a path that names no file does nothing.
    [Fact]
    public void LeavesTheModuleAlone() =>
        Assert.Equal(0, Assert.IsAssignableFrom<IWasmCoreModuleSimilarFunctionEditor>(new BrowserLinkSimilarFunctionSkip())
            .Merge("no such module", "no such module"));
}
