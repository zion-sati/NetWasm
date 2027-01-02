// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

// SingleConstantCallRewriter replaces a static call of one float argument with the constant it returns where the
// argument is a float constant, read from the instruction before the call in its block, nops aside, and the
// evaluator knows the result: the load becomes a nop and the call the push of the result.
public sealed class SingleConstantCallRewriterTests
{
    private static readonly MethodInstanceModel Sin = Function(CliValueKind.F4);

    [Fact]
    public void AConstantArgumentBecomesTheResult()
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.5f)),
            Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Sin)),
            Instruction(2, CilOperation.Return));
        var results = new FixedResults(new CilOperand.ConstantF4(0.25f));

        var rewritten = Rule(body, results).Rewrite(body);

        Assert.Equal([(Sin, 0.5f)], results.Asked);
        Assert.Equal(
            [
                Instruction(0, CilOperation.Nop),
                Instruction(1, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.25f)),
                Instruction(2, CilOperation.Return),
            ],
            rewritten.Instructions);
    }

    // IsKnownConstant answers with an int32: the call becomes an ldc.i4.
    [Fact]
    public void AnInt32ResultPushesAnInt32()
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.5f)),
            Instruction(1, CilOperation.Nop),
            Instruction(2, CilOperation.Nop),
            Instruction(3, CilOperation.Call, new CilOperand.MethodInstance(Sin)),
            Instruction(4, CilOperation.Return));

        var rewritten = Rule(body, new FixedResults(new CilOperand.ConstantI4(1))).Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), rewritten.Instructions[3]);
    }

    // An inlined callee's parameter: a local every path into which stored the constant. The store stays.
    [Fact]
    public void ALocalHoldingAConstantIsTheArgument()
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.5f)),
            Instruction(1, CilOperation.StoreLocal, new CilOperand.Index(1)),
            Instruction(2, CilOperation.LoadLocal, new CilOperand.Index(1)),
            Instruction(3, CilOperation.Call, new CilOperand.MethodInstance(Sin)),
            Instruction(4, CilOperation.Return));
        var results = new FixedResults(new CilOperand.ConstantF4(0.25f));

        var rewritten = Rule(body, results).Rewrite(body);

        Assert.Equal([(Sin, 0.5f)], results.Asked);
        Assert.Equal(body.Instructions[..2], rewritten.Instructions[..2]);
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[2].Operation);
        Assert.Equal(CilOperation.LoadFloat32, rewritten.Instructions[3].Operation);
    }

    // A float64 constant passed for a float parameter is the float it converts to only when it converts exactly.
    [Theory]
    [InlineData(0.5, true)]
    [InlineData(-0.0, true)]
    [InlineData(0.1, false)]
    [InlineData(1e300, false)]
    public void AFloat64ConstantCountsOnlyWhenItIsAFloat(double value, bool folds)
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat64, new CilOperand.ConstantF8(value)),
            Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Sin)),
            Instruction(2, CilOperation.Return));
        var results = new FixedResults(new CilOperand.ConstantF4(0.25f));

        var rewritten = Rule(body, results).Rewrite(body);

        if (!folds)
        {
            Assert.Same(body, rewritten);
            Assert.Empty(results.Asked);
            return;
        }
        Assert.Equal(BitConverter.DoubleToInt64Bits(value), BitConverter.DoubleToInt64Bits(Assert.Single(results.Asked).Argument));
        Assert.Equal(CilOperation.LoadFloat32, rewritten.Instructions[1].Operation);
    }

    [Fact]
    public void AnUnknownResultLeavesTheCall()
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(1e30f)),
            Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Sin)),
            Instruction(2, CilOperation.Return));

        Assert.Same(body, Rule(body, new FixedResults(null)).Rewrite(body));
    }

    // An argument whose value the flow does not know, an argument that is not the instruction before the call in its
    // block (the call starts a block, after nops or not), and a call of an instance method, of a method of two
    // arguments or a float64, or of no method at all, are not asked about.
    [Theory]
    [InlineData("argument")]
    [InlineData("block")]
    [InlineData("nops")]
    [InlineData("instance")]
    [InlineData("two")]
    [InlineData("double")]
    [InlineData("unresolved")]
    public void OtherCallsAreNotAsked(string shape)
    {
        CilOperand callee = shape switch
        {
            "instance" => new CilOperand.MethodInstance(Function(CliValueKind.F4, isStatic: false)),
            "two" => new CilOperand.MethodInstance(Function(CliValueKind.F4, CliValueKind.F4)),
            "double" => new CilOperand.MethodInstance(Function(CliValueKind.F8)),
            "unresolved" => new CilOperand.None(),
            _ => new CilOperand.MethodInstance(Sin),
        };
        CilInstruction[] code = shape switch
        {
            "argument" =>
            [
                Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(1f)),
                Instruction(1, CilOperation.Pop),
                Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
                Instruction(3, CilOperation.Call, callee),
                Instruction(4, CilOperation.Return),
            ],
            "block" =>
            [
                Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.5f)),
                Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(2)),
                Instruction(2, CilOperation.Call, callee),
                Instruction(3, CilOperation.Return),
            ],
            "nops" =>
            [
                Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.5f)),
                Instruction(1, CilOperation.Branch, new CilOperand.BranchTarget(2)),
                Instruction(2, CilOperation.Nop),
                Instruction(3, CilOperation.Call, callee),
                Instruction(4, CilOperation.Return),
            ],
            _ =>
            [
                Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.5f)),
                Instruction(1, CilOperation.Call, callee),
                Instruction(2, CilOperation.Return),
            ],
        };
        var body = Floats(code);
        var results = new FixedResults(new CilOperand.ConstantF4(0.25f));

        Assert.Same(body, Rule(body, results).Rewrite(body));
        Assert.Empty(results.Asked);
    }

    // A floating constant comes from an ldc.r4 or ldc.r8: a body without one, or without a call, is not analyzed.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABodyWithoutAFloatConstantOrACallIsKept(bool constant)
    {
        var body = Floats(
            constant
                ? Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.5f))
                : Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            constant ? Instruction(1, CilOperation.Pop) : Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Sin)),
            Instruction(2, CilOperation.Return));

        Assert.Same(body, new SingleConstantCallRewriter(new UnusedGraphs(), Flow(), new FloatingConstantReader(), new MethodFacts(),
            new FixedResults(new CilOperand.ConstantF4(0.25f))).Rewrite(body));
    }

    // A call beside the constant that takes no float has nothing to fold either.
    [Fact]
    public void ABodyWithoutACallOfAFloatFunctionPaysForNoFlow()
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.5f)),
            Instruction(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(2, CilOperation.Call, new CilOperand.MethodInstance(Function(CliValueKind.I4))),
            Instruction(3, CilOperation.Return));

        Assert.Same(body, new SingleConstantCallRewriter(new UnusedGraphs(), Flow(), new FloatingConstantReader(), new MethodFacts(),
            new FixedResults(new CilOperand.ConstantF4(0.25f))).Rewrite(body));
    }

    [Fact]
    public void AResultOfAnotherTypeThrows()
    {
        var body = Floats(
            Instruction(0, CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.5f)),
            Instruction(1, CilOperation.Call, new CilOperand.MethodInstance(Sin)),
            Instruction(2, CilOperation.Return));

        Assert.Throws<InvalidOperationException>(() => Rule(body, new FixedResults(new CilOperand.ConstantI8(1))).Rewrite(body));
    }

    [Fact]
    public void ANullBodyThrows() => Assert.Throws<ArgumentNullException>(() =>
        new SingleConstantCallRewriter(new UnusedGraphs(), Flow(), new FloatingConstantReader(), new MethodFacts(), new FixedResults(null))
            .Rewrite(null!));

    private static SingleConstantCallRewriter Rule(CilMethodBody body, ISingleConstantCallEvaluator results) =>
        new(Graph(body), Flow(), new FloatingConstantReader(), new MethodFacts(), results);

    // A static method's body, with a float32 argument and float64 and float32 locals.
    private static CilMethodBody Floats(params CilInstruction[] instructions) =>
        new(Method().Definition with { Signature = MethodSignatureModel.Create(CliValueKind.F4, CliValueKind.F4) }, 4,
            [CliValueKind.F8, CliValueKind.F4], [.. instructions]);

    // A static (or instance) method of CoreLib's System.MathF returning a float and taking these.
    private static MethodInstanceModel Function(CliValueKind first, params CliValueKind[] rest) => Function(first, true, rest);

    private static MethodInstanceModel Function(CliValueKind first, bool isStatic, params CliValueKind[] rest)
    {
        var owner = new AssemblyIdentity(CoreLibrary.Name);
        var signature = MethodSignatureModel.Create(CliValueKind.F4, [first, .. rest]);
        var definition = new MethodDefinitionModel(new(owner, 0x06000002), new(owner, 0x02000002), "Sin", isStatic, signature, 1);
        return new(definition, CliTypeIdentity.Named(owner, "System", "MathF", isValueType: false), [], signature);
    }

    private sealed class FixedResults(CilOperand? result) : ISingleConstantCallEvaluator
    {
        internal List<(MethodInstanceModel Method, float Argument)> Asked { get; } = [];

        public CilOperand? Evaluate(MethodInstanceModel method, float argument)
        {
            Asked.Add((method, argument));
            return result;
        }
    }

    private sealed class UnusedGraphs : IControlFlowGraphBuilder
    {
        public ControlFlowGraph Build(CilMethodBody body) => throw new InvalidOperationException("Not analyzed.");
    }
}
