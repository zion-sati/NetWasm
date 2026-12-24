// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Forwarding;

public sealed class ValueReceiverReaderTests
{
    private static readonly ManagedInliningPlan Callee =
        Plan(Instance("Read", false, Integer), Body([], [I(0, CilOperation.Return)]));

    // <push the receiver>; ldc; call Point::Read(int); ret
    [Theory]
    [InlineData("LoadLocalAddress", true)]
    [InlineData("LoadArgumentAddress", true)]
    [InlineData("LoadLocal", false)]
    public void AnAddressLoadIsRepeatedAndAnyOtherAddressSpilled(string push, bool repeated)
    {
        var caller = Caller(Push(push), [], [CliValueKind.ManagedAddress], [CliValueKind.ManagedAddress, CliValueKind.I4]);
        var receiver = new ValueReceiverReader(new GivenArgumentWrites()).Read(caller, 2, Callee);

        Assert.NotNull(receiver);
        Assert.Equal(repeated ? caller.Body.Instructions[0] : null, receiver.Value.Address);
        // A body that writes its receiver cannot repeat the load.
        Assert.Null(new ValueReceiverReader(new GivenArgumentWrites(0)).Read(caller, 2, Callee)!.Value.Address);
    }

    [Fact]
    public void AReceiverNotPassedByAddressHasNone()
    {
        var reader = new ValueReceiverReader(new GivenArgumentWrites());
        var body = Push("LoadLocal");
        Assert.Null(reader.Read(Caller(body, [], [CliValueKind.ValueType], [CliValueKind.ValueType, CliValueKind.I4]), 2, Callee));
        Assert.Null(reader.Read(Caller(body, [], [], [CliValueKind.I4]), 2, Callee));
        Assert.Null(reader.Read(Caller(body, [], [], null), 2, Callee));
    }

    // An address on the stack where the call's block starts has no known load.
    [Fact]
    public void AnAddressFromAnotherBlockIsSpilled()
    {
        var body = Push("LoadLocalAddress") with { };
        body = body with { Instructions = body.Instructions.SetItem(3, I(3, CilOperation.Branch, Target(1))) };
        var receiver = new ValueReceiverReader(new GivenArgumentWrites()).Read(
            Caller(body, [], [CliValueKind.ManagedAddress], [CliValueKind.ManagedAddress, CliValueKind.I4]), 2, Callee);

        Assert.Equal(new ValueReceiver(null), receiver);
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var reader = new ValueReceiverReader(new GivenArgumentWrites());
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, 0, Callee));
        Assert.Throws<ArgumentNullException>(() => reader.Read(Caller(Push("LoadLocal")), 0, null!));
    }

    private static InliningCaller Caller(CilMethodBody body, params CliValueKind[]?[] stacks) =>
        InliningShapes.Caller(Producers(body, stacks));

    private static CilMethodBody Push(string operation) => Body([Point],
    [
        I(0, Enum.Parse<CilOperation>(operation), Local(0)), I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        I(2, CilOperation.Call, Of(Callee.Method)), I(3, CilOperation.Return),
    ]);
}
