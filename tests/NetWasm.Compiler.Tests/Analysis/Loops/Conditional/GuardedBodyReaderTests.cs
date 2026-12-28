// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

// Whole loops run on desktop in ConditionalLoopVectorizerTests.
public sealed class GuardedBodyReaderTests
{
    // Local 1 is the sum the loop makes, local 2 another. A vector of iterations has no value of a sum for each of its lanes.
    [Theory]
    [InlineData("the limit", true)]
    [InlineData("the sum", false)]
    [InlineData("the sum on the left", false)]
    [InlineData("an element and the sum", false)]
    [InlineData("a sum of the sums", false)]
    public void ASumIsReadOnlyByItsOwnFold(string reads, bool taken)
    {
        var x = Item(I4);
        CilInstruction[] skip = [To(CilOperation.BranchIfLessThanOrEqualSigned, Step)];
        var sum = Folds(1, x, CilOperation.Add);
        CilInstruction[] body = reads switch
        {
            "the limit" => [.. x, Arg(Limit), .. skip, .. sum],
            "the sum" => [.. x, Local(1), .. skip, .. sum],
            "the sum on the left" => [Local(1), .. x, .. skip, .. sum],
            "an element and the sum" => [.. x, Local(1), I(CilOperation.Add), Arg(Limit), .. skip, .. sum],
            _ => [.. x, Arg(Limit), .. skip, .. sum, .. Folds(2, [Local(1)], CilOperation.Add)],
        };
        var loop = new ElementwiseLoopHeader(0,
            [.. body.Select((instruction, index) => instruction with
            {
                Offset = index,
                NextOffset = index + 1,
                Operand = instruction.Operand is CilOperand.BranchTarget ? new CilOperand.BranchTarget(body.Length) : instruction.Operand,
            })],
            [Arg(End)], [0, 1, 2]);

        var read = new GuardedBodyReader(
                new LoopGuardFinder(), new GuardComparisonReader(), new AdditionMarker(), new ElementwiseBodyParser(new NoCalls(), new PureMethods()),
                new UncertainReadFinder(), new LaneFoldSelector(new ElementwiseLaneSupportDecider()))
            .Read(loop, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]);

        Assert.Equal(taken, read is not null);
    }

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
