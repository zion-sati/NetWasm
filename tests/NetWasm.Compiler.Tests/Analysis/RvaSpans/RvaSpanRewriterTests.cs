// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.RvaSpans;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.RvaSpans.RvaSpanFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RvaSpans;

// The rewrite of the candidates that passed every check, over a fake of the field reader.
public sealed class RvaSpanRewriterTests
{
    private readonly Fields _fields = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var body = Body(code => code.AssignSpan().Return());

        Assert.Throws<ArgumentNullException>(() => new RvaSpanRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!, Candidates()));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(body, null!));
    }

    [Fact]
    public void NoCandidateLeavesTheBodyAsItIs()
    {
        var body = Body(code => code.AssignSpan().ReadSpanLength().Return());

        Assert.Same(body, Rewriter().Rewrite(body, Candidates()));
    }

    [Fact]
    public void TheStoreTheProducerAndTheAddressAreRemovedAndALengthLoadBecomesTheElementCount()
    {
        var body = Body(code => code.AssignSpan().ReadSpanLength().Return());
        _fields.Answers[3] = "_length";

        var result = Rewriter().Rewrite(body, Candidates((0, new(0, 1, Data), [2])));

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.LoadInt32, CilOperation.Pop, CilOperation.Return],
            result.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(4), result.Instructions[3].Operand);
        Assert.All(result.Instructions.Take(3), static instruction => Assert.Equal(new CilOperand.None(), instruction.Operand));
        Assert.Equal(body.Instructions.Select(static instruction => instruction.Offset), result.Instructions.Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void AnyOtherFieldLoadBecomesTheAddressOfTheData()
    {
        var body = Body(code => code.AssignSpan().Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.LoadField, new CilOperand.FieldInstance(Reference)).Op(CilOperation.Pop).Return());
        _fields.Answers[3] = "_reference";

        var result = Rewriter().Rewrite(body, Candidates((0, new(0, 1, Data), [2])));

        Assert.Equal(CilOperation.LoadStaticFieldAddress, result.Instructions[3].Operation);
        Assert.Equal(new CilOperand.FieldInstance(Data.Field), result.Instructions[3].Operand);
        Assert.Equal(CilOperation.Nop, result.Instructions[2].Operation);
    }

    [Fact]
    public void ALoadOfTheLocalsValueBecomesTheSpanReadFromTheDataItself()
    {
        var body = Body(code => code.AssignSpan().Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).Return());

        var result = Rewriter().Rewrite(body, Candidates((0, new(0, 1, Data), [2])));

        Assert.Equal(CilOperation.CreateReadOnlySpanFromRva, result.Instructions[2].Operation);
        Assert.Equal(Data, result.Instructions[2].Operand);
        Assert.Equal(CilOperation.Nop, result.Instructions[0].Operation);
        Assert.Equal(CilOperation.Nop, result.Instructions[1].Operation);
        Assert.Empty(_fields.Asked);
    }

    [Fact]
    public void EachCandidateIsRewrittenAndTheBodyItselfIsNotChanged()
    {
        var body = Body(code => code.AssignSpan(0).AssignSpan(1).ReadSpanLength(0).Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return(), Span, Span);
        _fields.Answers[5] = "_length";

        var result = Rewriter().Rewrite(body, Candidates((0, new(0, 1, Data), [4]), (1, new(2, 3, Data), [7])));

        Assert.Equal(
            [
                CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Nop,
                CilOperation.LoadInt32, CilOperation.Pop, CilOperation.CreateReadOnlySpanFromRva, CilOperation.Pop, CilOperation.Return,
            ],
            result.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(CilOperation.CreateReadOnlySpanFromRva, body.Instructions[0].Operation);
        Assert.Same(body.Method, result.Method);
    }

    private RvaSpanRewriter Rewriter() => new(_fields);

    private sealed class Fields : IRvaSpanFieldReader
    {
        public Dictionary<int, string> Answers { get; } = [];

        public List<int> Asked { get; } = [];

        public string? Read(CilInstruction instruction, CilOperand.ReadOnlySpanData view)
        {
            Asked.Add(instruction.Offset);
            return Answers.GetValueOrDefault(instruction.Offset);
        }
    }
}
