// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class ControlTransfersTests
{
    [Theory]
    [InlineData(CilOperation.Nop, true)]
    [InlineData(CilOperation.BranchIfTrue, true)]
    [InlineData(CilOperation.Branch, false)]
    [InlineData(CilOperation.Leave, false)]
    [InlineData(CilOperation.Return, false)]
    [InlineData(CilOperation.Throw, false)]
    [InlineData(CilOperation.Rethrow, false)]
    [InlineData(CilOperation.EndFinally, false)]
    [InlineData(CilOperation.EndFilter, false)]
    public void OnlyAJumpOrAnExitDoesNotFallThrough(CilOperation operation, bool falls) =>
        Assert.Equal(falls, ControlTransfers.FallsThrough(Instruction(0, operation)));
}
