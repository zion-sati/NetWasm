// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones.Exceptions;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class OnlyCallsThrowTests
{
    // An ordinary program's division and allocation can throw. Here each one stops the program or goes on.
    [Theory]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.CallIndirect)]
    [InlineData(CilOperation.NewObject)]
    public void AThrowAndACallReachAHandler(CilOperation operation) => Assert.False(new OnlyCallsThrow().Classify(operation));

    [Theory]
    [InlineData(CilOperation.Divide)]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.NewArray)]
    [InlineData(CilOperation.CastClass)]
    public void AFailedCheckDoesNot(CilOperation operation)
    {
        Assert.True(new OnlyCallsThrow().Classify(operation));
        Assert.False(new NonThrowingInstructionClassifier().Classify(operation));
    }

    [Fact]
    public void NoCallDoesInAProgramWithoutAThrow() => Assert.True(new NothingThrows().Classify(CilOperation.Call));
}
