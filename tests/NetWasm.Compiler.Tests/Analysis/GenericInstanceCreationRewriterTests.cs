// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

public sealed class GenericInstanceCreationRewriterTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    private static readonly EntityKey RuntimeTypeKey = new(CoreLib, 0x02000020);
    private static readonly EntityKey HelperKey = new(CoreLib, 0x02000030);
    private static readonly EntityKey ConstructorKey = new(CoreLib, 0x06000300);
    private static readonly EntityKey OtherConstructorKey = new(CoreLib, 0x06000301);
    private static readonly CliTypeIdentity RuntimeType = CliTypeIdentity.Named(CoreLib, "System", "RuntimeType", false);
    private static readonly CliTypeIdentity Helper = CliTypeIdentity.Named(CoreLib, "System.Collections.Generic", "GenericArraySortHelper`1", false);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(CoreLib, "Fixture", "Pair`2", false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Named(CoreLib, "System", "Int32", true);
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Named(CoreLib, "System", "String", false);

    [Fact]
    public void ACreationOverConstantClosedTypesBecomesTheConstruction()
    {
        var body = CreationBody(Helper, Int32, null);
        var resolver = new Instances();

        var rewritten = Rule(body, resolver: resolver).Rewrite(body);

        Assert.All(rewritten.Instructions.Take(5), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        var construction = rewritten.Instructions[5];
        Assert.Equal(CilOperation.NewObject, construction.Operation);
        var constructor = Assert.IsType<CilOperand.MethodInstance>(construction.Operand).Value;
        Assert.Equal(CliTypeIdentity.GenericInstantiation(Helper, [Int32]), constructor.DeclaringType);
        Assert.Equal(ConstructorKey.MetadataToken, resolver.Token);
        Assert.Equal([Int32], resolver.Context!.Value.TypeArguments);
    }

    [Fact]
    public void ATwoArgumentCreationConstructsBoth()
    {
        var body = CreationBody(Pair, Int32, Text);

        var rewritten = Rule(body, arity: 2).Rewrite(body);

        Assert.All(rewritten.Instructions.Take(6), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        Assert.Equal(CliTypeIdentity.GenericInstantiation(Pair, [Int32, Text]),
            Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[6].Operand).Value.DeclaringType);
    }

    [Fact]
    public void ArgumentsCastToRuntimeTypeAreConstantsToo()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Helper)),
            Instruction(1, CilOperation.MaterializeType),
            Instruction(2, CilOperation.CastClass, new CilOperand.TypeIdentity(RuntimeType)),
            Instruction(3, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Int32)),
            Instruction(4, CilOperation.MaterializeType),
            Instruction(5, CilOperation.CastClass, new CilOperand.TypeIdentity(RuntimeType)),
            Instruction(6, CilOperation.LoadNull),
            Instruction(7, CilOperation.Call, new CilOperand.MethodInstance(Creation())),
            Instruction(8, CilOperation.Return));

        var rewritten = Rule(body).Rewrite(body);

        Assert.All(rewritten.Instructions.Take(7), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        Assert.Equal(CilOperation.NewObject, rewritten.Instructions[7].Operation);
    }

    public static TheoryData<string> Declined() =>
    [
        "constraints",
        "struct",
        "interface",
        "abstract",
        "arity",
        "open argument",
        "not named",
        "no public constructor",
        "constructor with parameters",
    ];

    [Theory]
    [MemberData(nameof(Declined))]
    public void ATypeTheCompilerCannotConstructIsLeftToTheMethod(string reason)
    {
        var generic = reason == "not named" ? CliTypeIdentity.SzArray(Helper) : Helper;
        var argument = reason == "open argument" ? CliTypeIdentity.GenericParameter(false, 0) : Int32;
        var definition = Definition(arity: reason == "arity" ? 2 : 1) with
        {
            IsValueType = reason == "struct",
            IsInterface = reason == "interface",
            IsAbstract = reason == "abstract",
        };
        var constructor = reason switch
        {
            "no public constructor" => Constructor() with { IsPublic = false },
            "constructor with parameters" => Constructor() with
            {
                Signature = MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4),
            },
            _ => Constructor(),
        };
        var body = CreationBody(generic, argument, null);

        var rule = new GenericInstanceCreationRewriter(Graph(body), new MethodFacts(), new Symbols(), new Definitions(definition),
            new Methods(constructor), new Instances(), new Constraints(reason != "constraints"));

        Assert.Same(body, rule.Rewrite(body));
    }

    [Fact]
    public void ANonConstantArgumentIsLeftToTheMethod()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Helper)),
            Instruction(1, CilOperation.MaterializeType),
            Instruction(2, CilOperation.LoadArgument, new CilOperand.ConstantI4(0)),
            Instruction(3, CilOperation.LoadNull),
            Instruction(4, CilOperation.Call, new CilOperand.MethodInstance(Creation())),
            Instruction(5, CilOperation.Return));

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    public static TheoryData<string> OtherCalls() =>
    [
        "instance",
        "other name",
        "other type",
        "two parameters",
        "call virtual",
    ];

    [Theory]
    [MemberData(nameof(OtherCalls))]
    public void AnyOtherCallIsLeftAsWritten(string call)
    {
        var method = call switch
        {
            "instance" => Creation(isStatic: false),
            "other name" => Creation(name: "CreateInstanceDefaultCtor"),
            "other type" => Creation(declaringType: HelperKey),
            "two parameters" => Creation(parameters: 2),
            _ => Creation(),
        };
        var operation = call == "call virtual" ? CilOperation.CallVirtual : CilOperation.Call;
        var body = CreationBody(Helper, Int32, null, new CilInstruction(5, 6, operation, new CilOperand.MethodInstance(method)));

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    [Fact]
    public void ABodyWithoutTypeObjectsIsReturnedWithoutBuildingItsGraph()
    {
        var body = Body(Instruction(0, CilOperation.LoadNull), Instruction(1, CilOperation.Return));
        var rule = new GenericInstanceCreationRewriter(new UnbuiltGraph(), new MethodFacts(), new Symbols(), new Definitions(Definition(1)),
            new Methods(Constructor()), new Instances(), new Constraints(true));

        Assert.Same(body, rule.Rewrite(body));
    }

    [Fact]
    public void DoesNotConsumeArgumentsAcrossBlockEntries()
    {
        var body = CreationBody(Helper, Int32, null);
        body = body with { Instructions = body.Instructions.Add(Instruction(7, CilOperation.Branch, new CilOperand.BranchTarget(2))) };

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    [Fact]
    public void RejectsMissingDependenciesAndBody()
    {
        var body = CreationBody(Helper, Int32, null);
        var graph = Graph(body);
        var calls = new MethodFacts();
        var symbols = new Symbols();
        var definitions = new Definitions(Definition(1));
        var methods = new Methods(Constructor());
        var instances = new Instances();
        var constraints = new Constraints(true);
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(null!, calls, symbols, definitions, methods, instances, constraints));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, null!, symbols, definitions, methods, instances, constraints));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, calls, null!, definitions, methods, instances, constraints));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, calls, symbols, null!, methods, instances, constraints));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, calls, symbols, definitions, null!, instances, constraints));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, calls, symbols, definitions, methods, null!, constraints));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, calls, symbols, definitions, methods, instances, null!));
        Assert.Throws<ArgumentNullException>(() => new GenericInstanceCreationRewriter(graph, calls, symbols, definitions, methods, instances, constraints).Rewrite(null!));
    }

    private static GenericInstanceCreationRewriter Rule(CilMethodBody body, int arity = 1, Instances? resolver = null) =>
        new(Graph(body), new MethodFacts(), new Symbols(), new Definitions(Definition(arity)), new Methods(Constructor()),
            resolver ?? new Instances(), new Constraints(true));

    // GenericArraySortHelper`1, or Pair`2 for two arguments.
    private static TypeDefinitionModel Definition(int arity) =>
        new(HelperKey, arity == 2 ? "Fixture" : "System.Collections.Generic", arity == 2 ? "Pair`2" : "GenericArraySortHelper`1",
            false, [], [OtherConstructorKey, ConstructorKey])
        {
            GenericArity = arity,
        };

    private static MethodDefinitionModel Constructor() =>
        new(ConstructorKey, HelperKey, ".ctor", false, MethodSignatureModel.Create(CliValueKind.Void), 0) { IsPublic = true };

    private static MethodInstanceModel Creation(string name = "CreateInstanceForAnotherGenericParameter", bool isStatic = true,
        EntityKey? declaringType = null, int parameters = 3)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference,
            [.. Enumerable.Repeat(CliValueKind.ManagedReference, parameters)]);
        return new(new(new(CoreLib, 0x06000200), declaringType ?? RuntimeTypeKey, name, isStatic, signature, parameters),
            RuntimeType, [], signature);
    }

    private static CilMethodBody CreationBody(CliTypeIdentity generic, CliTypeIdentity first, CliTypeIdentity? second, CilInstruction? call = null)
    {
        var instructions = new List<CilInstruction>
        {
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(generic)),
            Instruction(1, CilOperation.MaterializeType),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(first)),
            Instruction(3, CilOperation.MaterializeType),
        };
        if (second is null)
        {
            instructions.Add(Instruction(4, CilOperation.LoadNull));
        }
        else
        {
            instructions.Add(Instruction(4, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(second)));
            instructions.Add(Instruction(5, CilOperation.MaterializeType));
        }
        var offset = instructions.Count;
        instructions.Add((call ?? Instruction(offset, CilOperation.Call, new CilOperand.MethodInstance(Creation()))) with
        {
            Offset = offset,
            NextOffset = offset + 1,
        });
        instructions.Add(Instruction(offset + 1, CilOperation.Return));
        return Body([.. instructions]);
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key == RuntimeTypeKey ? "System.RuntimeType" : "System.Collections.Generic.Helper";

        public string Format(MethodDefinitionModel method) => method.Name;
    }

    private sealed class Definitions(TypeDefinitionModel definition) : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => definition;
    }

    // The definition's other method is a static constructor; its instance constructor is the one given.
    private sealed class Methods(MethodDefinitionModel constructor) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == ConstructorKey
            ? constructor
            : constructor with { Key = key, Name = ".cctor", IsStatic = true };
    }

    private sealed class Instances : IMethodInstanceResolver
    {
        internal int Token { get; private set; }

        internal CliGenericContext? Context { get; private set; }

        public MethodInstanceModel ResolveMethodInstance(
            AssemblyIdentity source, int metadataToken, string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null)
        {
            Token = metadataToken;
            Context = genericContext;
            var signature = MethodSignatureModel.Create(CliValueKind.Void);
            return new(new(new(source, metadataToken), HelperKey, ".ctor", false, signature, 0), Helper, [], signature);
        }
    }

    private sealed class Constraints(bool satisfied) : IClosedGenericConstraintClassifier
    {
        public bool Satisfies(CliTypeIdentity type) => satisfied;
    }

    private sealed class UnbuiltGraph : NetWasm.Compiler.ControlFlow.IControlFlowGraphBuilder
    {
        public NetWasm.Compiler.ControlFlow.ControlFlowGraph Build(CilMethodBody body) => throw new InvalidOperationException("built");
    }
}
