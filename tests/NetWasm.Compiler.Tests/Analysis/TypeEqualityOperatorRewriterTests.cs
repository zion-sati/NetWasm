// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class TypeEqualityOperatorRewriterTests
{
    private static readonly AssemblyIdentity s_assembly = new("in-memory");

    [Fact]
    public void LowersEqualityToCompareEqual()
    {
        var body = Body(Operator("op_Equality"), new CilOperand.BranchTarget(0));

        var rewritten = Rule(Operator("op_Equality")).Rewrite(body);

        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.CompareEqual, CilOperation.BranchIfTrue, CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.None(), rewritten.Instructions[2].Operand);
        Assert.Equal(new CilOperand.BranchTarget(0), rewritten.Instructions[3].Operand);
    }

    [Fact]
    public void LowersInequalityToNegatedCompareEqualAndRenumbersBranches()
    {
        var body = Body(Operator("op_Inequality"), new CilOperand.BranchTarget(4));

        var rewritten = Rule(Operator("op_Inequality")).Rewrite(body);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.LoadArgument, CilOperation.CompareEqual, CilOperation.LoadInt32,
                CilOperation.CompareEqual, CilOperation.BranchIfTrue, CilOperation.Return,
            ],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(0), rewritten.Instructions[3].Operand);
        Assert.Equal(new CilOperand.BranchTarget(6), rewritten.Instructions[5].Operand);
        Assert.Equal(Enumerable.Range(0, 7), rewritten.Instructions.Select(instruction => instruction.Offset));
    }

    [Theory]
    [InlineData("System.Type", "Equals", true, 2)]
    [InlineData("System.Type", "op_Equality", false, 2)]
    [InlineData("System.Type", "op_Equality", true, 1)]
    [InlineData("System.Object", "op_Equality", true, 2)]
    [InlineData("System.Reflection.MemberInfo", "op_Inequality", true, 2)]
    public void LeavesOtherCallsUnchanged(string declaringType, string name, bool isStatic, int parameters)
    {
        var target = Target(declaringType, name, isStatic, parameters);
        var body = Body(target, new CilOperand.BranchTarget(0));

        Assert.Same(body, new TypeEqualityOperatorRewriter(new Calls(target), new Symbols(declaringType)).Rewrite(body));
    }

    [Fact]
    public void LeavesUnresolvedCallsAndVirtualCallsUnchanged()
    {
        var target = Operator("op_Equality");
        var body = Body(target, new CilOperand.BranchTarget(0));
        var virtualBody = body with
        {
            Instructions = body.Instructions.SetItem(2, body.Instructions[2] with { Operation = CilOperation.CallVirtual }),
        };

        Assert.Same(body, new TypeEqualityOperatorRewriter(new Calls(null), new Symbols("System.Type")).Rewrite(body));
        Assert.Same(virtualBody, Rule(target).Rewrite(virtualBody));
    }

    [Fact]
    public void RejectsMissingDependenciesAndBody()
    {
        Assert.Throws<ArgumentNullException>(() => new TypeEqualityOperatorRewriter(null!, new Symbols("System.Type")));
        Assert.Throws<ArgumentNullException>(() => new TypeEqualityOperatorRewriter(new Calls(null), null!));
        Assert.Throws<ArgumentNullException>(() => Rule(Operator("op_Equality")).Rewrite(null!));
    }

    private static TypeEqualityOperatorRewriter Rule(MethodInstanceModel target) => new(new Calls(target), new Symbols("System.Type"));

    private static MethodInstanceModel Operator(string name) => Target("System.Type", name, true, 2);

    private static MethodInstanceModel Target(string declaringType, string name, bool isStatic, int parameters)
    {
        var signature = parameters == 2
            ? MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference)
            : MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference);
        var separator = declaringType.LastIndexOf('.');
        var owner = CliTypeIdentity.Named(s_assembly, declaringType[..separator], declaringType[(separator + 1)..], false);
        var definition = new MethodDefinitionModel(new EntityKey(s_assembly, 10), new EntityKey(s_assembly, 11), name, isStatic,
            signature, 0);
        return new MethodInstanceModel(definition, owner, [], signature);
    }

    private static CilMethodBody Body(MethodInstanceModel target, CilOperand branch) => new(
        new MethodDefinitionModel(new EntityKey(s_assembly, 1), new EntityKey(s_assembly, 2), "Run", true,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ManagedReference), 1),
        2,
        [],
        [
            new CilInstruction(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new CilInstruction(1, 2, CilOperation.LoadArgument, new CilOperand.Index(1)),
            new CilInstruction(2, 3, CilOperation.Call, new CilOperand.MethodInstance(target)),
            new CilInstruction(3, 4, CilOperation.BranchIfTrue, branch),
            new CilInstruction(4, 5, CilOperation.Return, new CilOperand.None()),
        ]);

    private sealed class Calls(MethodInstanceModel? target) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => target;
    }

    // Formats every declaring type key as the name of the type the test's resolved call names.
    private sealed class Symbols(string declaringType) : ISymbolFormatter
    {
        public string Format(EntityKey key) => declaringType;

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
