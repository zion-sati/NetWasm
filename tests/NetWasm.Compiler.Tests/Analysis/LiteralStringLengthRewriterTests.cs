// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// String.Length read off a literal becomes the literal's length, in bodies built here for Run(bool flag) returning
// int: the literal right before the read, or a local every reaching store gives it, through call or callvirt. The
// receiver's load becomes a nop and the offsets stay. A local two literals reach, a local whose address is taken, a
// parameter, null, another string method, a receiver that is not the instruction right before the read and a read a
// branch enters keep the read.
public sealed class LiteralStringLengthRewriterTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "System", "Other", isValueType: false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    public static TheoryData<string, int?> Reads() => new()
    {
        { "literal", 5 },
        { "literal through callvirt", 5 },
        { "empty literal", 0 },
        { "local", 5 },
        { "local stored in another block", 5 },
        { "local two stores agree on", 5 },
        { "local two literals reach", null },
        { "local whose address is taken", null },
        { "local never stored", null },
        { "parameter", null },
        { "null", null },
        { "another string method", null },
        { "another type's get_Length", null },
        { "receiver behind a dup", null },
        { "read a branch enters", null },
    };

    [Theory]
    [MemberData(nameof(Reads))]
    public void ReadsALiteralsLengthAsTheConstant(string read, int? length)
    {
        var body = Body([String, Int32], code => Read(code, read).Return());

        var rewritten = Rewriter().Rewrite(body);

        if (length is not { } constant)
        {
            Assert.Same(body, rewritten);
            return;
        }
        var index = body.Instructions.ToList().FindIndex(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "get_Length" });
        Assert.Equal(CilOperation.Nop, rewritten.Instructions[index - 1].Operation);
        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[index].Operation);
        Assert.Equal(constant, Assert.IsType<CilOperand.ConstantI4>(rewritten.Instructions[index].Operand).Value);
        Assert.Equal(
            body.Instructions.Select(static instruction => (instruction.Offset, instruction.NextOffset)),
            rewritten.Instructions.Select(static instruction => (instruction.Offset, instruction.NextOffset)));
        Assert.Equal(
            body.Instructions.Where((_, position) => position != index && position != index - 1),
            rewritten.Instructions.Where((_, position) => position != index && position != index - 1));
    }

    [Fact]
    public void ReadsEachLiteralOfMany()
    {
        var body = Body([String, Int32], code => code
            .Op(CilOperation.LoadString, new CilOperand.UserString("abc")).Op(CilOperation.Call, StringMethod("get_Length"))
            .Op(CilOperation.LoadString, new CilOperand.UserString("abcdefg")).Op(CilOperation.CallVirtual, StringMethod("get_Length"))
            .Op(CilOperation.Add).Return());

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadInt32, CilOperation.Nop, CilOperation.LoadInt32, CilOperation.Add, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal([3, 7], rewritten.Instructions.Select(static instruction => instruction.Operand)
            .OfType<CilOperand.ConstantI4>().Select(static constant => constant.Value));
    }

    [Fact]
    public void KeepsABodyWithoutLengthReads()
    {
        var body = Body([], code => code.Op(CilOperation.LoadInt32, 4).Return());

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void RejectsNulls()
    {
        var program = new Program();
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        var called = new OperandCalledMethodResolver();
        var stores = new ReachingStores(StoredSlots.Locals);
        Assert.Throws<ArgumentNullException>(() => new LiteralStringLengthRewriter(null!, stacks, called, stores));
        Assert.Throws<ArgumentNullException>(() => new LiteralStringLengthRewriter(graphs, null!, called, stores));
        Assert.Throws<ArgumentNullException>(() => new LiteralStringLengthRewriter(graphs, stacks, null!, stores));
        Assert.Throws<ArgumentNullException>(() => new LiteralStringLengthRewriter(graphs, stacks, called, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static CilBuilder Read(CilBuilder code, string read) => read switch
    {
        "literal" => Length(code.Op(CilOperation.LoadString, new CilOperand.UserString("&amp;"))),
        "literal through callvirt" => code.Op(CilOperation.LoadString, new CilOperand.UserString("&amp;"))
            .Op(CilOperation.CallVirtual, StringMethod("get_Length")),
        "empty literal" => Length(code.Op(CilOperation.LoadString, new CilOperand.UserString(""))),
        "local" => Length(Stored(code, "&amp;").Local(CilOperation.LoadLocal, 0)),
        "local stored in another block" => Length(Stored(code, "&amp;").Branch(CilOperation.Branch, "next").Label("next")
            .Local(CilOperation.LoadLocal, 0)),
        "local two stores agree on" => Length(Branches(code, "&amp;", "&amp;")),
        "local two literals reach" => Length(Branches(code, "&amp;", "&lt;")),
        "local whose address is taken" => Length(Stored(code, "&amp;").Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.Pop).Local(CilOperation.LoadLocal, 0)),
        "local never stored" => Length(code.Local(CilOperation.LoadLocal, 0)),
        "parameter" => Length(code.Op(CilOperation.LoadArgument, new CilOperand.Index(1))),
        "null" => Length(code.Op(CilOperation.LoadNull)),
        "another string method" => code.Op(CilOperation.LoadString, new CilOperand.UserString("&amp;"))
            .Op(CilOperation.Call, StringMethod("GetHashCode")),
        "another type's get_Length" => code.Op(CilOperation.LoadString, new CilOperand.UserString("&amp;"))
            .Op(CilOperation.Call, StringMethod("get_Length", Other)),
        "receiver behind a dup" => Length(Length(code.Op(CilOperation.LoadString, new CilOperand.UserString("&amp;"))
            .Op(CilOperation.Duplicate)).Op(CilOperation.Pop)),
        // The literal reaches the read on both paths, the load right before it on one only.
        _ => Length(Stored(code, "&amp;").Op(CilOperation.LoadString, new CilOperand.UserString("&amp;"))
            .Op(CilOperation.LoadArgument, new CilOperand.Index(0)).Branch(CilOperation.BranchIfTrue, "read")
            .Op(CilOperation.Pop).Local(CilOperation.LoadLocal, 0).Label("read")),
    };

    private static CilBuilder Stored(CilBuilder code, string literal) =>
        code.Op(CilOperation.LoadString, new CilOperand.UserString(literal)).Local(CilOperation.StoreLocal, 0);

    private static CilBuilder Branches(CilBuilder code, string first, string second) =>
        code.Op(CilOperation.LoadArgument, new CilOperand.Index(0)).Branch(CilOperation.BranchIfTrue, "second")
            .Op(CilOperation.LoadString, new CilOperand.UserString(first)).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "read")
            .Label("second").Op(CilOperation.LoadString, new CilOperand.UserString(second)).Local(CilOperation.StoreLocal, 0)
            .Label("read").Local(CilOperation.LoadLocal, 0);

    private static CilBuilder Length(CilBuilder code) => code.Op(CilOperation.Call, StringMethod("get_Length"));

    private static CilOperand.MethodInstance StringMethod(string name, CliTypeIdentity? owner = null)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000020), new(Assembly, 0x02000030), name, false, signature, 1);
        return new(new MethodInstanceModel(definition, owner ?? String, [], signature));
    }

    private static LiteralStringLengthRewriter Rewriter()
    {
        var program = new Program();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new OperandCalledMethodResolver(), new ReachingStores(StoredSlots.Locals));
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
