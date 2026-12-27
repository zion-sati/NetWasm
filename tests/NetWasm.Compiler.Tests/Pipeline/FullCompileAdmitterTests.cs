// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Pipeline;

public sealed class FullCompileAdmitterTests
{
    [Fact]
    public void OnlyALoadedCompilerLeavesFullCompilesToOthers()
    {
        new FullCompileAdmitter().Admit();

        Assert.Throws<FullCompileNeededException>(new RefusingFullCompileAdmitter().Admit);
    }
}
