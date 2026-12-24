// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class CallingInstructionClassifierTests
{
    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.CallIndirect)]
    [InlineData(CilOperation.NewObject)]
    [InlineData(CilOperation.NewArray)]
    [InlineData(CilOperation.Box)]
    [InlineData(CilOperation.CastClass)]
    [InlineData(CilOperation.IsInstance)]
    [InlineData(CilOperation.UnboxAny)]
    [InlineData(CilOperation.LoadVirtualFunction)]
    public void AnInstructionWhoseLoweringCallsAndReturnsCalls(CilOperation operation) =>
        Assert.True(CallingInstructionClassifier.Instance.Calls(Instruction(operation)));

    // Plain data movement and arithmetic make no call; a throw never returns, so nothing is live after it.
    [Theory]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.StoreLocal)]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.StoreField)]
    [InlineData(CilOperation.LoadArrayElement)]
    [InlineData(CilOperation.Unbox)]
    [InlineData(CilOperation.LoadFunction)]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.Return)]
    public void AnInstructionWithoutAReturningCallDoesNotCall(CilOperation operation) =>
        Assert.False(CallingInstructionClassifier.Instance.Calls(Instruction(operation)));

    [Fact]
    public void ANullInstructionFails() =>
        Assert.Throws<ArgumentNullException>(() => CallingInstructionClassifier.Instance.Calls(null!));

    private static CilInstruction Instruction(CilOperation operation) =>
        new(0, 1, operation, new CilOperand.None());
}
