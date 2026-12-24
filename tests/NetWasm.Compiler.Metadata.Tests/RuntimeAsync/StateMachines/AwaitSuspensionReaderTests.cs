// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class AwaitSuspensionReaderTests
{
    private static AwaitSuspension? Read(ImmutableArray<CilInstruction> code, int call = 12, int stateLocal = 0) =>
        new AwaitSuspensionReader().Read(code, call, stateLocal, Positions(code));

    [Fact]
    public void AnAwaitIsReadFromItsStateStoreToItsGetResult()
    {
        var code = Awaiting(Task());

        Assert.Equal(Suspension, Read(code));
        // Without the machine's address before it, GetResult's awaiter is where the resumption ends.
        Assert.Equal(Suspension with { ResumeEnd = 16 }, Read(With(code, 6, CilOperation.BranchIfTrue, To(16))));
    }

    // Each instruction of the shape, written otherwise.
    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(13)]
    [InlineData(16)]
    [InlineData(17)]
    public void AnAwaitWrittenOtherwiseIsNotRead(int changed) =>
        Assert.Null(Read(With(Awaiting(Task()), changed, CilOperation.Nop)));

    // Another state local, a completed test that goes back, on to a missing offset or to the last instruction, another
    // awaiter read, a call of another name, and an await at the body's end.
    [Fact]
    public void AnAwaitOfOtherOperandsIsNotRead()
    {
        var code = Awaiting(Task());

        Assert.Null(Read(code, stateLocal: 5));
        Assert.Null(Read(With(code, 6, CilOperation.BranchIfTrue, To(13))));
        Assert.Null(Read(With(code, 6, CilOperation.BranchIfTrue, To(99))));
        Assert.Null(Read(With(code, 6, CilOperation.BranchIfTrue, To(18))));
        Assert.Null(Read(With(code, 16, CilOperation.LoadLocalAddress, Slot(3))));
        Assert.Null(Read(With(code, 17, CilOperation.Call, Calls("Other"))));
        Assert.Null(Read(With(code, 5, CilOperation.Call, Calls("Other"))));
        Assert.Null(Read(code[..13]));
        // The machine's address as the body's last instruction.
        Assert.Null(Read(With(code, 18, CilOperation.LoadArgument, Slot(0)).SetItem(6, code[6] with { Operand = To(18) })));
    }

    // A state store with no completed test before it, and one further back than a suspension reaches.
    [Fact]
    public void AStateStoreOutOfPlaceIsNotRead()
    {
        var code = Awaiting(Task());
        var bare = Code([.. code[7..].Select(instruction => (instruction.Operation, instruction.Operand))]);
        Assert.Null(Read(bare, call: 5));

        (CilOperation, CilOperand)[] far = [.. code[..11].Select(instruction => (instruction.Operation, instruction.Operand)),
            .. Enumerable.Repeat((CilOperation.Nop, None), 30), (CilOperation.Call, Calls("AwaitUnsafeOnCompleted", Builder)),
            (CilOperation.Leave, To(0))];
        Assert.Null(Read(Code(far), call: 41));
    }

    [Fact]
    public void PositionsAreRequired() =>
        Assert.Throws<ArgumentNullException>("positions", () => new AwaitSuspensionReader().Read([], 0, 0, null!));
}
