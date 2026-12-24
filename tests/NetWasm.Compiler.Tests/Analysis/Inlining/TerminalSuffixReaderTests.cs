// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Inlining;

using static TerminalContinuationShapes;

public sealed class TerminalSuffixReaderTests
{
    private readonly ITerminalSuffixReader _reader =
        Assert.IsAssignableFrom<ITerminalSuffixReader>(new TerminalSuffixReader());

    [Fact]
    public void ReadsTheStraightLineInstructionsAfterTheCallThatEndInTheReturn()
    {
        var (request, suffix) = Request();

        Assert.Equal(suffix.ToArray(), _reader.Read(request)!.Value.ToArray());
    }

    [Fact]
    public void AnEmptyOrReturnlessSuffixIsNotTerminal()
    {
        var (request, _) = Request();
        var instructions = request.CallerBody.Instructions;

        Assert.Null(_reader.Read(request with { CallIndex = instructions.Length - 1 }));
        Assert.Null(_reader.Read(request with
        {
            CallerBody = request.CallerBody with
            {
                Instructions = instructions.SetItem(3, new(3, 4, CilOperation.Nop, new CilOperand.None())),
            },
        }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NonVoidCallerRequiresExactlyOneValueOfItsReturnKind(int variant)
    {
        var (request, _) = Request();
        var stacks = request.InstructionEntryStacks.ToDictionary();
        stacks[3] = variant switch
        {
            0 => [],
            1 => [CliValueKind.F4],
            _ => [CliValueKind.I4, CliValueKind.I4],
        };

        Assert.Null(_reader.Read(request with { InstructionEntryStacks = stacks }));
    }

    [Fact]
    public void RejectsAMissingCallerReturnProof()
    {
        var (request, _) = Request();
        var stacks = request.InstructionEntryStacks.ToDictionary();
        stacks.Remove(3);

        Assert.Null(_reader.Read(request with { InstructionEntryStacks = stacks }));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void VoidCallerRequiresAnEmptyReturnStack(bool instanceMetadata, bool residual)
    {
        var (request, _) = Request();
        var method = Method("VoidCaller", MethodSignatureModel.Create(Void, Int32), 5);
        var instructions = request.CallerBody.Instructions.SetItem(2,
            new(2, 3, CilOperation.Nop, new CilOperand.None()));
        var body = Body(method.Definition, instructions) with { MethodInstance = instanceMetadata ? method : null };
        var stacks = request.InstructionEntryStacks.ToDictionary();
        stacks[3] = residual ? [CliValueKind.I4] : [];

        var result = _reader.Read(request with { CallerBody = body, InstructionEntryStacks = stacks });

        if (residual) Assert.Null(result);
        else Assert.Equal(instructions[2..].ToArray(), result!.Value.ToArray());
    }

    [Theory]
    [InlineData(CilOperation.Branch)]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned)]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.Leave)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.EndFilter)]
    [InlineData(CilOperation.Return)]
    [InlineData(CilOperation.LocalAllocate)]
    [InlineData(CilOperation.Constrained)]
    [InlineData(CilOperation.Volatile)]
    [InlineData(CilOperation.Readonly)]
    [InlineData(CilOperation.Unaligned)]
    [InlineData(CilOperation.Break)]
    public void RejectsControlTransfersAndUnsupportedPrefixes(CilOperation operation)
    {
        var (request, _) = Request();
        CilOperand operand = operation == CilOperation.Branch
            ? new CilOperand.BranchTarget(3)
            : new CilOperand.None();
        var instructions = request.CallerBody.Instructions.SetItem(2, new(2, 3, operation, operand));

        Assert.Null(_reader.Read(request with
        {
            CallerBody = request.CallerBody with { Instructions = instructions },
        }));
    }

    [Fact]
    public void RequiresARequest()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!));
    }
}
