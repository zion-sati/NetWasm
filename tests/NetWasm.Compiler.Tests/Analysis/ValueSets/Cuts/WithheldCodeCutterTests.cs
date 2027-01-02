// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.Cuts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Cuts;

public sealed class WithheldCodeCutterTests
{
    private static readonly WithheldCodeCutter Cutter = new(new UnreachableInstructionRewriter(new ControlFlowGraphBuilderFactory().Create(),
        new UnreachableInstructionEraser()));

    // The branch still leads to 4, where the stop is now, and what the stop is in front of is gone.
    [Fact]
    public void AStopTakesThePlaceOfTheCode()
    {
        var body = Body(Take, [], At(CilOperation.LoadArgument, 0), To(CilOperation.BranchIfTrue, 4), Number(1), Op(CilOperation.Return),
            Number(2), Number(3), Op(CilOperation.Add), Op(CilOperation.Return)).Body;

        var cut = Cutter.Cut(body, [4], []);

        Assert.Equal(
        [
            CilOperation.LoadArgument, CilOperation.BranchIfTrue, CilOperation.LoadInt32, CilOperation.Return,
            CilOperation.LoadNull, CilOperation.Throw, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Return,
        ], cut.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.BranchTarget(4), cut.Instructions[1].Operand);
        Assert.Equal(new CilOperand.NeverRuns { RuledOut = true }, cut.Instructions[5].Operand);
        Assert.Equal(body.MaxStack + 1, cut.MaxStack);
    }

    // The call stays, with the arguments it is given. Its result goes where it has one.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStopFollowsAnInstructionThatNeverEnds(bool leavesValue)
    {
        var body = Body(Main, [], leavesValue
            ? [Number(3), With(CilOperation.Call, Take), With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.Return)]
            : [Op(CilOperation.Nop), With(CilOperation.Call, Main), Op(CilOperation.Nop), Op(CilOperation.Return)]).Body;

        var cut = Cutter.Cut(body, [], [new(1, new(ValueSource.Object, ValueSet.Of(1)), leavesValue)]);

        CilOperation[] popped = leavesValue ? [CilOperation.Pop] : [];
        Assert.Equal([body.Instructions[0].Operation, CilOperation.Call, .. popped, CilOperation.LoadNull, CilOperation.Throw],
            cut.Instructions.Take(4 + popped.Length).Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.NeverRuns { RuledOut = true }, cut.Instructions[3 + popped.Length].Operand);
        Assert.DoesNotContain(cut.Instructions, static instruction => instruction.Operation == CilOperation.StoreStaticField);
    }

    // The load may go later, so the stop says by itself what it waits for.
    [Fact]
    public void AStopAfterAnUnmadeClassesFieldNamesTheClass()
    {
        var body = Body(Main, [], Number(3), With(CilOperation.Call, Take), Op(CilOperation.Pop), Op(CilOperation.Return)).Body;

        var cut = Cutter.Cut(body, [], [new(1, ValueGate.Made(Take.Definition.DeclaringType), LeavesValue: true) { Unmade = Take.Definition.DeclaringType }]);

        Assert.Equal(new CilOperand.NeverRuns { RuledOut = true, Unmade = Take.Definition.DeclaringType }, cut.Instructions[4].Operand);
    }

    [Fact]
    public void TheBodyIsRequired() => Assert.Throws<ArgumentNullException>(() => Cutter.Cut(null!, [], []));
}
