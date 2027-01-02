// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// The code after a call that never returns is dead: the call is followed by a throw that never runs.
public sealed class NonReturningCallRewriterTests
{
    private static readonly CilMethodBody Throws = Body(Instruction(0, CilOperation.LoadNull), Instruction(1, CilOperation.Throw));

    [Theory]
    [InlineData(CliValueKind.Void)]
    [InlineData(CliValueKind.I4)]
    public void ACallOfABodyWithoutAReturnEndsItsBlock(CliValueKind returned)
    {
        var called = Called(returned);
        var rewritten = Rewriter(Facts(called, Throws)).Rewrite(Calling(called));

        CilOperation[] added = returned == CliValueKind.Void ? [] : [CilOperation.Pop];
        Assert.Equal([CilOperation.Call, .. added, CilOperation.LoadNull, CilOperation.Throw, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.IsType<CilOperand.NeverRuns>(rewritten.Instructions[^2].Operand);
        Assert.Equal(Calling(called).MaxStack + 1, rewritten.MaxStack);
    }

    [Fact]
    public void ACallThatMayReturnStays()
    {
        var called = Called(CliValueKind.Void);
        AssertStays(Facts(called, Body(Instruction(0, CilOperation.Return))), Calling(called));
        var intrinsic = Facts(called, Throws);
        intrinsic.IsIntrinsic = true;
        AssertStays(intrinsic, Calling(called));
        var bodiless = called with { Definition = called.Definition with { RelativeVirtualAddress = 0 } };
        AssertStays(Facts(called, Throws), Calling(bodiless));
        var parameter = CliTypeIdentity.GenericParameter(method: true, 0);
        AssertStays(Facts(called, Throws), Calling(called with { MethodArguments = [parameter] }));
        AssertStays(Facts(called, Throws), Calling(called with { DeclaringType = CliTypeIdentity.GenericInstantiation(Owner, [parameter]) }));
    }

    [Theory]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    public void ACallAlreadyFollowedByAThrowStays(CilOperation next)
    {
        var called = Called(CliValueKind.Void);
        AssertStays(Facts(called, Throws), Body(Call(called), Instruction(1, next)));
    }

    [Fact]
    public void AnotherInstructionOrAnUnresolvedCallStays()
    {
        var called = Called(CliValueKind.Void);
        AssertStays(Facts(called, Throws), Body(Call(called) with { Operation = CilOperation.CallVirtual }, Instruction(1, CilOperation.Return)));
        AssertStays(Facts(called, Throws), Body(Call(called) with { Operand = new CilOperand.None() }, Instruction(1, CilOperation.Return)));
        Assert.Throws<ArgumentNullException>(() => Rewriter(new()).Rewrite(null!));
        Assert.Throws<ArgumentNullException>("methodBodies", () => new ReturningMethodClassifier(null!, new MethodFacts()));
        Assert.Throws<ArgumentNullException>("intrinsics", () => new ReturningMethodClassifier(new MethodFacts(), null!));
        Assert.Throws<ArgumentNullException>("method", () => new ReturningMethodClassifier(new MethodFacts(), new MethodFacts()).Classify(null!));
    }

    private static void AssertStays(MethodFacts facts, CilMethodBody body) => Assert.Same(body, Rewriter(facts).Rewrite(body));

    private static NonReturningCallRewriter Rewriter(MethodFacts facts) => new(facts, new ReturningMethodClassifier(facts, facts));

    private static MethodFacts Facts(MethodInstanceModel called, CilMethodBody body)
    {
        var facts = new MethodFacts();
        facts.Bodies[called.Definition.Key] = body;
        return facts;
    }

    private static MethodInstanceModel Called(CliValueKind returned)
    {
        var signature = MethodSignatureModel.Create(returned);
        return Method(2) with { Definition = Method(2).Definition with { Signature = signature }, Signature = signature };
    }

    private static CilInstruction Call(MethodInstanceModel called) =>
        Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(called));

    private static CilMethodBody Calling(MethodInstanceModel called) => Body(Call(called), Instruction(1, CilOperation.Return));
}
