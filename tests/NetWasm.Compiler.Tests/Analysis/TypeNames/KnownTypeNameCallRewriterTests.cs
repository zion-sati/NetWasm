// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static Constants.ConstantRewriteTestSupport;
using static KnownTypeNameFixtures;

public sealed class KnownTypeNameCallRewriterTests
{
    // "..." + typeof(T) in C#: dup, a null test that skips the call, the call.
    [Fact]
    public void ANameReadBehindANullTestIsText()
    {
        var body = Body(
            Token(0),
            TypeOf(1, Known),
            Instruction(2, CilOperation.Duplicate),
            Instruction(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(7)),
            Instruction(4, CilOperation.Pop),
            Instruction(5, CilOperation.LoadNull),
            Instruction(6, CilOperation.Branch, new CilOperand.BranchTarget(8)),
            NameRead(7),
            Instruction(8, CilOperation.Pop),
            Instruction(9, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(10, CilOperation.Return));

        var rewritten = Rewriter().Rewrite(body).Instructions;

        Assert.Equal(12, rewritten.Length);
        Assert.Equal(CilOperation.Pop, rewritten[7].Operation);
        Assert.Equal("Name of Fixture.Known", Text(rewritten[8]));
        // The branches follow the instruction that was added.
        Assert.Equal(7, Assert.IsType<CilOperand.BranchTarget>(rewritten[3].Operand).Offset);
        Assert.Equal(9, Assert.IsType<CilOperand.BranchTarget>(rewritten[6].Operand).Offset);
    }

    // x.GetType() stays, for the exception it throws when x is null.
    [Fact]
    public void ANameOfAnObjectOfOnePossibleTypeIsTextAndItsNullCheckStays()
    {
        var rewritten = Rewriter().Rewrite(Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType, new CilOperand.ExactType(Known)),
            NameRead(2),
            Instruction(3, CilOperation.Pop),
            Instruction(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(5, CilOperation.Return))).Instructions;

        Assert.Equal([CilOperation.LoadArgument, CilOperation.GetObjectType, CilOperation.Pop, CilOperation.LoadString],
            rewritten.Take(4).Select(static instruction => instruction.Operation));
        Assert.Equal("Name of Fixture.Known", Text(rewritten[3]));
    }

    [Fact]
    public void ANameOfOneOfTwoTypesIsRead()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            Token(2),
            TypeOf(3, Known),
            Instruction(4, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            Token(5),
            TypeOf(6, Other),
            NameRead(7),
            Instruction(8, CilOperation.Pop),
            Instruction(9, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(10, CilOperation.Return));

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void ANameOfAnotherObjectInAMethodThatNamesATypeIsRead()
    {
        var body = Body(
            Token(0),
            TypeOf(1, Known),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            NameRead(4),
            Instruction(5, CilOperation.Pop),
            Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(7, CilOperation.Return));

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void ATypeWithoutThatNameIsRead()
    {
        var body = Body([Token(0), TypeOf(1, Known), NameRead(2), .. Drops(3)]);

        Assert.Same(body, Rewriter(new UnreadTypeNameReader()).Rewrite(body));
    }

    // No name is read in code nothing reaches, and the analysis has no stack there.
    [Fact]
    public void ACallNothingReachesStays()
    {
        var body = Body([.. Returns(0), Token(2), TypeOf(3, Known), NameRead(4), .. Drops(5)]);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // Following values costs an analysis, which a method that cannot change is spared.
    [Fact]
    public void AMethodThatReadsNoNameOrNamesNoTypeIsNotAnalyzed()
    {
        var noName = Body([Token(0), TypeOf(1, Known), .. Drops(2)]);
        var noType = Body([Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)), NameRead(1), .. Drops(2)]);

        Assert.Same(noName, Rewriter(graphs: new NoGraphs()).Rewrite(noName));
        Assert.Same(noType, Rewriter(graphs: new NoGraphs()).Rewrite(noType));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static CilInstruction NameRead(int offset)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference);
        return Instruction(offset, CilOperation.CallVirtual, new CilOperand.MethodInstance(new(
            new(new(Assembly, 0x06000050), TypeKey, "get_Name", false, signature, 1), Owner, [], signature)));
    }

    private static KnownTypeNameCallRewriter Rewriter(IClosedTypeNameReader? names = null, IControlFlowGraphBuilder? graphs = null) =>
        new(new NameCalls(), Analyzer(graphs), names ?? new KindNames());

    private sealed class NameCalls : ITypeNameCallReader
    {
        public TypeNameKind? Read(CilInstruction call) =>
            call.Operand is CilOperand.MethodInstance { Value.Definition.Name: "get_Name" } ? TypeNameKind.Name : null;
    }
}
