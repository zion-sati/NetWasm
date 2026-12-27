// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// In bodies of Run(bool flag, string text): the load of a local that every reaching store gives one literal loads the
// literal. A local two literals or another value reach, one whose address is taken and one never stored stay loads.
public sealed class LiteralLocalLoadRewriterTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    [Theory]
    [InlineData("stored", "name")]
    [InlineData("stored in another block", "name")]
    [InlineData("two stores agree", "name")]
    [InlineData("two literals", null)]
    [InlineData("a literal or a parameter", null)]
    [InlineData("its address is taken", null)]
    [InlineData("another local", null)]
    public void ALocalsLoadBecomesTheOneLiteralItHolds(string local, string? literal)
    {
        var body = Body([String, String], code => Load(code, local).Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 0).Return());

        var rewritten = Rewriter().Rewrite(body);

        if (literal is null)
        {
            Assert.Same(body, rewritten);
            return;
        }
        var index = body.Instructions.ToList().FindLastIndex(static instruction => instruction.Operation == CilOperation.LoadLocal);
        Assert.Equal(body.Instructions[index] with { Operation = CilOperation.LoadString, Operand = new CilOperand.UserString(literal) },
            rewritten.Instructions[index]);
        Assert.Equal(body.Instructions.Where((_, position) => position != index),
            rewritten.Instructions.Where((_, position) => position != index));
    }

    [Fact]
    public void ABodyThatStoresNoLiteralIsNotRead()
    {
        var body = Body([String], code => code.Op(CilOperation.LoadString, new CilOperand.UserString("name")).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 0).Return());

        Assert.Same(body, new LiteralLocalLoadRewriter(new ControlFlowGraphBuilderFactory().Create(), new Unread()).Rewrite(body));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new LiteralLocalLoadRewriter(null!, new Unread()));
        Assert.Throws<ArgumentNullException>(() => new LiteralLocalLoadRewriter(new ControlFlowGraphBuilderFactory().Create(), null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static CilBuilder Load(CilBuilder code, string local) => local switch
    {
        "stored" => Stored(code, "name").Local(CilOperation.LoadLocal, 0),
        "stored in another block" => Stored(code, "name").Branch(CilOperation.Branch, "next").Label("next").Local(CilOperation.LoadLocal, 0),
        "two stores agree" => Branches(code, "name", "name"),
        "two literals" => Branches(code, "name", "other"),
        "a literal or a parameter" => Stored(code, "name").Op(CilOperation.LoadArgument, new CilOperand.Index(0))
            .Branch(CilOperation.BranchIfTrue, "read").Op(CilOperation.LoadArgument, new CilOperand.Index(1))
            .Local(CilOperation.StoreLocal, 0).Label("read").Local(CilOperation.LoadLocal, 0),
        "its address is taken" => Stored(code, "name").Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 0),
        _ => Stored(code, "name").Local(CilOperation.LoadLocal, 1),
    };

    private static CilBuilder Stored(CilBuilder code, string literal) =>
        code.Op(CilOperation.LoadString, new CilOperand.UserString(literal)).Local(CilOperation.StoreLocal, 0);

    private static CilBuilder Branches(CilBuilder code, string first, string second) =>
        code.Op(CilOperation.LoadArgument, new CilOperand.Index(0)).Branch(CilOperation.BranchIfTrue, "second")
            .Op(CilOperation.LoadString, new CilOperand.UserString(first)).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "read")
            .Label("second").Op(CilOperation.LoadString, new CilOperand.UserString(second)).Local(CilOperation.StoreLocal, 0)
            .Label("read").Local(CilOperation.LoadLocal, 0);

    private static LiteralLocalLoadRewriter Rewriter() => new(new ControlFlowGraphBuilderFactory().Create(),
        KnownLengthAnalyzerFactory.Create(Stacks(), new OperandCalledMethodResolver()));

    private sealed class Unread : IKnownLengthAnalyzer
    {
        public KnownLengths Analyze(CilMethodBody body, ControlFlowGraph graph) => throw new InvalidOperationException("read");
    }

    private static ITypedStackValidator Stacks()
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    private static CilMethodBody Body(CliTypeIdentity[] locals, Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedReference), 1);
        return new(method, 8, [.. locals.Select(static local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. locals],
        };
    }

    private sealed class OperandCalledMethodResolver : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }

    private sealed class Program : ITypeDefinitionResolver, IFieldRepository, ITypeRepository, IMethodRepository
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
