// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static GenericCreationShapes;

public sealed class GenericInstanceCreationRewriterTests
{
    [Fact]
    public void ACreationWhoseArgumentsAndConstructorResolveBecomesTheConstruction()
    {
        var body = CreationBody(Helper, Int32, null);
        var calls = new Calls(isCreation: true);
        var arguments = new Arguments(new GenericCreationArguments(0, [Helper, Int32]));
        var constructors = new Constructors(Resolved());

        var rewritten = Rule(body, calls, arguments, constructors).Rewrite(body);

        Assert.All(rewritten.Instructions.Take(5), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        var construction = rewritten.Instructions[5];
        Assert.Equal(CilOperation.NewObject, construction.Operation);
        Assert.Same(constructors.Result, Assert.IsType<CilOperand.MethodInstance>(construction.Operand).Value);
        Assert.Equal(CilOperation.Return, rewritten.Instructions[6].Operation);
        Assert.Equal(5, arguments.Call);
        Assert.Equal([Helper, Int32], constructors.Types);
    }

    [Fact]
    public void OnlyTheArgumentsFromWhereTheyStartAreConsumed()
    {
        var body = CreationBody(Helper, Int32, null);
        var arguments = new Arguments(new GenericCreationArguments(2, [Helper, Int32]));

        var rewritten = Rule(body, new Calls(isCreation: true), arguments, new Constructors(Resolved())).Rewrite(body);

        Assert.Equal(body.Instructions[0], rewritten.Instructions[0]);
        Assert.Equal(body.Instructions[1], rewritten.Instructions[1]);
        Assert.All(rewritten.Instructions.Skip(2).Take(3), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        Assert.Equal(CilOperation.NewObject, rewritten.Instructions[5].Operation);
    }

    [Fact]
    public void ACallThatIsNoCreationAsksNeitherOfTheOtherActors()
    {
        var body = CreationBody(Helper, Int32, null);
        var arguments = new Arguments(new GenericCreationArguments(0, [Helper, Int32]));
        var constructors = new Constructors(Resolved());

        Assert.Same(body, Rule(body, new Calls(isCreation: false), arguments, constructors).Rewrite(body));
        Assert.Null(arguments.Call);
        Assert.Null(constructors.Types);
    }

    [Fact]
    public void ArgumentsThatAreNoConstantTypesLeaveTheCallAndAskNoConstructor()
    {
        var body = CreationBody(Helper, Int32, null);
        var constructors = new Constructors(Resolved());

        Assert.Same(body, Rule(body, new Calls(isCreation: true), new Arguments(null), constructors).Rewrite(body));
        Assert.Null(constructors.Types);
    }

    [Fact]
    public void ATypeNoConstructorResolvesForLeavesTheCall()
    {
        var body = CreationBody(Helper, Int32, null);
        var arguments = new Arguments(new GenericCreationArguments(0, [Helper, Int32]));

        Assert.Same(body, Rule(body, new Calls(isCreation: true), arguments, new Constructors(null)).Rewrite(body));
    }

    [Fact]
    public void ABodyWithoutTypeObjectsIsReturnedWithoutBuildingItsGraph()
    {
        var body = Body(Instruction(0, CilOperation.LoadNull), Instruction(1, CilOperation.Return));
        var rule = new GenericInstanceCreationRewriter(
            new UnbuiltGraph(), new Calls(isCreation: true), new Arguments(null), new Constructors(null));

        Assert.Same(body, rule.Rewrite(body));
    }

    [Fact]
    public void RejectsMissingDependenciesAndBody()
    {
        var body = CreationBody(Helper, Int32, null);
        var graph = Graph(body);
        var calls = new Calls(isCreation: true);
        var arguments = new Arguments(null);
        var constructors = new Constructors(null);

        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(null!, calls, arguments, constructors));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, null!, arguments, constructors));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, calls, null!, constructors));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, calls, arguments, null!));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, calls, arguments, constructors).Rewrite(null!));
    }

    // The rewriter composed of its real actors.
    [Fact]
    public void ComposedOfItsActorsACreationOverConstantClosedTypesBecomesTheConstruction()
    {
        var body = CreationBody(Helper, Int32, null);

        var rewritten = Composed(body).Rewrite(body);

        Assert.All(rewritten.Instructions.Take(5), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        var constructor = Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[5].Operand).Value;
        Assert.Equal(CilOperation.NewObject, rewritten.Instructions[5].Operation);
        Assert.Equal(CliTypeIdentity.GenericInstantiation(Helper, [Int32]), constructor.DeclaringType);
    }

    [Fact]
    public void ComposedOfItsActorsATwoArgumentCreationConstructsBoth()
    {
        var body = CreationBody(Pair, Int32, Text);

        var rewritten = Composed(body, arity: 2).Rewrite(body);

        Assert.All(rewritten.Instructions.Take(6), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        Assert.Equal(CliTypeIdentity.GenericInstantiation(Pair, [Int32, Text]),
            Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[6].Operand).Value.DeclaringType);
    }

    [Fact]
    public void ComposedOfItsActorsDoesNotConsumeArgumentsAcrossBlockEntries()
    {
        var body = CreationBody(Helper, Int32, null);
        body = body with { Instructions = body.Instructions.Add(Instruction(7, CilOperation.Branch, new CilOperand.BranchTarget(2))) };

        Assert.Same(body, Composed(body).Rewrite(body));
    }

    private static GenericInstanceCreationRewriter Composed(CilMethodBody body, int arity = 1) =>
        new(Graph(body),
            new GenericCreationCallClassifier(new MethodFacts(), new Symbols()),
            new GenericCreationArgumentReader(),
            new GenericInstanceConstructorResolver(
                new Symbols(), new Definitions(Definition(arity)), new Methods(Constructor()), new Instances(), new Constraints(true)));

    private static GenericInstanceCreationRewriter Rule(
        CilMethodBody body, Calls calls, Arguments arguments, Constructors constructors) =>
        new(Graph(body), calls, arguments, constructors);

    private static MethodInstanceModel Resolved()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        return new(new(ConstructorKey, HelperKey, ".ctor", false, signature, 0), Helper, [], signature);
    }

    private sealed class Calls(bool isCreation) : IGenericCreationCallClassifier
    {
        public bool IsCreation(CilInstruction call) => call.Operation == CilOperation.Call && isCreation;
    }

    private sealed class Arguments(GenericCreationArguments? result) : IGenericCreationArgumentReader
    {
        public int? Call { get; private set; }

        public GenericCreationArguments? Read(CilInstruction[] operations, int call)
        {
            Call = call;
            return result;
        }
    }

    private sealed class Constructors(MethodInstanceModel? result) : IGenericInstanceConstructorResolver
    {
        public MethodInstanceModel? Result => result;

        public ImmutableArray<CliTypeIdentity>? Types { get; private set; }

        public MethodInstanceModel? Resolve(ImmutableArray<CliTypeIdentity> types)
        {
            Types = types;
            return result;
        }
    }
}
