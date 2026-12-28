// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

// The parts of `for (i = start; i < end; i++) body`, from a method that starts with it: the jump to the test at index 2, a
// body of one no-op or the one given, the step and the test.
public sealed class ElementwiseLoopHeaderReaderTests
{
    [Fact]
    public void ReadsTheCounterBodyBoundAndWrittenLocals()
    {
        var header = Read([Int(5), Store(3)], [Arg(2), I(CilOperation.LoadArrayLength), I(CilOperation.ConvertInt32)])!;

        Assert.Equal(0, header.Counter);
        Assert.Equal([CilOperation.LoadInt32, CilOperation.StoreLocal], header.Body.Select(static instruction => instruction.Operation));
        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadArrayLength, CilOperation.ConvertInt32], header.End.Select(static instruction => instruction.Operation));
        Assert.Equal([0, 3], header.Written.Order());
    }

    public static TheoryData<string> Bounds() => ["a sum", "a difference", "a no-op and a local", "an inclusive constant"];

    [Theory]
    [MemberData(nameof(Bounds))]
    public void ABoundIsAComputationTheLoopDoesNotChange(string bound)
    {
        var header = bound switch
        {
            "a sum" => Read([], [Arg(2), Int(1), I(CilOperation.Add)]),
            "a difference" => Read([], [Arg(2), Int(1), I(CilOperation.Subtract)]),
            "a no-op and a local" => Read([], [I(CilOperation.Nop), Local(4)]),
            _ => Read([], [Int(9)], CilOperation.BranchIfLessThanOrEqualSigned),
        };

        Assert.NotNull(header);
        if (bound == "an inclusive constant") Assert.Equal(new CilOperand.ConstantI4(10), Assert.Single(header.End).Operand);
    }

    public static TheoryData<string> Others() =>
        ["no counter", "no test near", "another start", "another step", "a step of another local", "a step into another local", "a step of 2", "an argument written", "a local's address",
            "an argument's address", "an inclusive bound", "the largest inclusive bound", "no bound", "a bound the loop writes", "a multiplied bound", "two bounds", "an addition of one value", "a length of nothing"];

    [Theory]
    [MemberData(nameof(Others))]
    public void OtherLoopsHaveNoHeader(string loop) => Assert.Null(loop switch
    {
        "no counter" => Read([], [Arg(2)], test: Arg(1)),
        "no test near" => Read([], [Arg(2), .. Enumerable.Repeat(I(CilOperation.Nop), 9)]),
        "another start" => Read([], [Arg(2)], start: 1),
        "another step" => Read([], [Arg(2)], step: [Local(0), Int(1), I(CilOperation.Subtract), Store(0)]),
        "a step of another local" => Read([], [Arg(2)], step: [Local(1), Int(1), I(CilOperation.Add), Store(0)]),
        "a step into another local" => Read([], [Arg(2)], step: [Local(0), Int(1), I(CilOperation.Add), Store(1)]),
        "a step of 2" => Read([], [Arg(2)], step: [Local(0), Int(2), I(CilOperation.Add), Store(0)]),
        "an argument written" => Read([Int(1), new(0, 0, CilOperation.StoreArgument, new CilOperand.Index(1))], [Arg(2)]),
        "a local's address" => Read([new(0, 0, CilOperation.LoadLocalAddress, new CilOperand.Index(1))], [Arg(2)]),
        "an argument's address" => Read([new(0, 0, CilOperation.LoadArgumentAddress, new CilOperand.Index(1))], [Arg(2)]),
        "an inclusive bound" => Read([], [Arg(2)], CilOperation.BranchIfLessThanOrEqualSigned),
        "the largest inclusive bound" => Read([], [Int(int.MaxValue)], CilOperation.BranchIfLessThanOrEqualSigned),
        "no bound" => Read([], []),
        "a bound the loop writes" => Read([Int(5), Store(3)], [Local(3)]),
        "a multiplied bound" => Read([], [Arg(2), Int(2), I(CilOperation.Multiply)]),
        "two bounds" => Read([], [Arg(2), Arg(1)]),
        "an addition of one value" => Read([], [Arg(2), I(CilOperation.Add)]),
        _ => Read([], [I(CilOperation.LoadArrayLength)]),
    });

    [Fact]
    public void RequiresItsCollaboratorAndAMethod()
    {
        Assert.Throws<ArgumentNullException>(() => new ElementwiseLoopHeaderReader(null!));
        Assert.Throws<ArgumentNullException>(() => new ElementwiseLoopHeaderReader(new IntCounterStepReader()).Read(null!, 0, 0));
    }

    private static ElementwiseLoopHeader? Read(CilInstruction[] body, CilInstruction[] bound, CilOperation branch = CilOperation.BranchIfLessThanSigned,
        CilInstruction? test = null, CilInstruction[]? step = null, int start = 3)
    {
        CilInstruction[] code =
        [
            Arg(1), Store(0), I(CilOperation.Branch), .. body, .. step ?? [Local(0), Int(1), I(CilOperation.Add), Store(0)],
            test ?? Local(0), .. bound, To(branch, start), I(CilOperation.Return),
        ];
        return new ElementwiseLoopHeaderReader(new IntCounterStepReader()).Read(
            Body([.. code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]), 2, 7 + body.Length);
    }

    private static CilMethodBody Body(ImmutableArray<CilInstruction> code) =>
        Loop([], []) with { Locals = [.. Enumerable.Repeat(CliValueKind.I4, 5)], LocalSignatureTypes = [.. Enumerable.Repeat(I4, 5)], Instructions = code };
}
