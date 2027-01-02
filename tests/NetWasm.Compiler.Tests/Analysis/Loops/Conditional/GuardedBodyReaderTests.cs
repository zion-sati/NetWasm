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

        Assert.Equal(taken, Read(body, new UncertainReadFinder()) is not null);
    }

    // An iteration that the first condition ends does not get to the second one, nor to the sum.
    [Fact]
    public void OnlyWhatTheFirstConditionComparesIsReadByEveryIteration()
    {
        var x = Item(I4);
        var reads = new Reads();

        var read = Read([.. x, Int(5), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), .. x, Int(9), To(CilOperation.BranchIfEqual, Step),
            .. Folds(1, x, CilOperation.Add)], reads);

        Assert.NotNull(read);
        Assert.Equal([new Linear(0, 5)], reads.Always.Cast<Binary>().Select(static compared => compared.Right));
        Assert.Equal([new Linear(0, 9)], reads.Rest.OfType<Binary>().Select(static compared => compared.Right));
    }

    private static GuardedBody? Read(CilInstruction[] body, IUncertainReadFinder reads)
    {
        var loop = new ElementwiseLoopHeader(0,
            [.. body.Select((instruction, index) => instruction with
            {
                Offset = index,
                NextOffset = index + 1,
                Operand = instruction.Operand is CilOperand.BranchTarget ? new CilOperand.BranchTarget(body.Length) : instruction.Operand,
            })],
            [Arg(End)], [0, 1, 2]);
        return new GuardedBodyReader(
                new LoopGuardFinder(), new GuardStatementWriter(new GuardComparisonReader(new ComparisonTestReader())), new AdditionMarker(),
                new ElementwiseBodyParser(new NoCalls(), new PureMethods()), reads, new LaneFoldSelector(new ElementwiseLaneSupportDecider()))
            .Read(loop, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]);
    }

    private sealed class Reads : IUncertainReadFinder
    {
        public IReadOnlyList<ElementwiseNode> Always { get; private set; } = [];

        public IReadOnlyList<ElementwiseNode> Rest { get; private set; } = [];

        public IReadOnlyList<Element> Find(IEnumerable<ElementwiseNode> always, IEnumerable<ElementwiseNode> rest, bool early)
        {
            (Always, Rest) = ([.. always], [.. rest]);
            return [];
        }
    }

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
