// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

public sealed class NonNullTestRewriterTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator())
        .Create(new Repository(), new Repository(), new Repository());

    private static CilMethodBody Rewrite(CilMethodBody body) => new NonNullTestRewriter(new NonNullBodyFlow(Graphs, Stacks, Flow())).Rewrite(body);

    private static CilOperation[] Operations(CilMethodBody body) => [.. body.Instructions.Select(static instruction => instruction.Operation)];

    // The object goes through two locals, the way an inlined callee tests its argument.
    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ATestOfAnObjectTestsOne(CilOperation test)
    {
        var body = Rewrite(Body(Method(1, returns: Void),
            [New(Owner), StoreLocal(0), LoadLocal(0), StoreLocal(1), LoadLocal(1), Branch(test, 6), Ret()], locals: [Object, Object]).Body);

        Assert.Equal([CilOperation.NewObject, CilOperation.StoreLocal, CilOperation.LoadLocal, CilOperation.StoreLocal, CilOperation.LoadLocal,
            CilOperation.Pop, CilOperation.LoadInt32, test, CilOperation.Return], Operations(body));
        Assert.Equal(new CilOperand.ConstantI4(1), body.Instructions[6].Operand);
        Assert.Equal(new CilOperand.BranchTarget(8), body.Instructions[7].Operand);
    }

    // A copy made for calls that pass an object of one class is never passed null there; the body it gives says no more
    // of its arguments than the one it was given.
    [Fact]
    public void AnArgumentACopyIsMadeForIsAnObject()
    {
        var method = Method(1, returns: Void, parameters: [Object, Object, Int32]) with
        {
            KnownArguments = KnownArgumentSet.Of([new(0, new KnownExactObject(Owner)), new(1, KnownNull.Instance), new(2, new KnownInt32(5))]),
        };
        var body = Rewrite(Body(method, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), Arg(1), Branch(CilOperation.BranchIfTrue, 4), Ret()]).Body);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.Pop, CilOperation.LoadInt32, CilOperation.BranchIfTrue,
            CilOperation.LoadArgument, CilOperation.BranchIfTrue, CilOperation.Return], Operations(body));
        Assert.Empty(body.NonNullArguments);
    }

    public static TheoryData<string> Kept() => ["argument", "call result", "null", "number", "no test", "no method"];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherTestStays(string why)
    {
        var test = Branch(CilOperation.BranchIfTrue, 2);
        var method = Method(1, returns: Void, parameters: [Object]);
        var body = Body(method, why switch
        {
            "argument" => [Arg(0), test, Ret()],
            // Not null as long as the callee's returns are not, which this body alone does not say.
            "call result" => [Call(Method(2)), test, Ret()],
            "null" => [Null(), test, Ret()],
            "number" => [Int(1), test, Ret()],
            "no test" => [Ret()],
            _ => [New(Owner), test, Ret()],
        }).Body;
        if (why == "no method") body = body with { MethodInstance = null };

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new NonNullTestRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}
