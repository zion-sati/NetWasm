// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

public sealed class CilControlTests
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
    public void OnlyAnInstructionThatEndsControlDoesNotFallThrough(CilOperation operation, bool falls) =>
        Assert.Equal(falls, CilControl.FallsThrough(operation));
}
