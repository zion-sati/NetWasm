// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class ClosedTypeAssignabilityRewriterTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    private static readonly EntityKey SystemTypeKey = new(CoreLib, 0x02000010);
    private static readonly CliTypeIdentity Animal = CliTypeIdentity.Named(Assembly, "Fixture", "Animal", false);
    private static readonly CliTypeIdentity Dog = CliTypeIdentity.Named(Assembly, "Fixture", "Dog", false);
    private static readonly CliTypeIdentity Walker = CliTypeIdentity.Named(Assembly, "Fixture", "IWalker", false);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Named(CoreLib, "System", "Object", false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Named(CoreLib, "System", "Int32", true);
    private static readonly CliTypeIdentity ListDefinition = CliTypeIdentity.Named(Assembly, "Fixture", "List`1", false);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsAssignableFromFoldsToWhatTheCandidatesRelationshipToTheTargetSays(bool assignable)
    {
        var relationships = new Relationships(assignable ? TypeRelationshipCharacteristics.Hierarchy : TypeRelationshipCharacteristics.None);
        var body = PairBody(Animal, Dog, Instance("IsAssignableFrom"));

        var rewritten = Rule(body, relationships).Rewrite(body);

        Assert.All(rewritten.Instructions.Take(4), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        Assert.Equal(CilOperation.LoadInt32, rewritten.Instructions[4].Operation);
        Assert.Equal(new CilOperand.ConstantI4(assignable ? 1 : 0), rewritten.Instructions[4].Operand);
        Assert.Equal((Dog, Animal), relationships.Asked.Single());
    }

    [Fact]
    public void IsAssignableToAsksTheReceiverAgainstItsArgument()
    {
        var relationships = new Relationships(TypeRelationshipCharacteristics.Hierarchy);
        var body = PairBody(Dog, Animal, Instance("IsAssignableTo"));

        var rewritten = Rule(body, relationships).Rewrite(body);

        Assert.Equal(new CilOperand.ConstantI4(1), rewritten.Instructions[4].Operand);
        Assert.Equal((Dog, Animal), relationships.Asked.Single());
    }

    [Fact]
    public void ATypeIdentityTheComparerCannotDecideIsLeftToTheRelationships()
    {
        var relationships = new Relationships(TypeRelationshipCharacteristics.Hierarchy);
        var body = PairBody(Animal, Dog, Instance("IsAssignableFrom"));

        var rewritten = Rule(body, relationships, same: null).Rewrite(body);

        Assert.Equal(new CilOperand.ConstantI4(1), rewritten.Instructions[4].Operand);
        Assert.Equal((Dog, Animal), relationships.Asked.Single());
    }

    [Fact]
    public void TheSameTypeIsAssignableWithoutAskingItsRelationships()
    {
        var relationships = new Relationships(TypeRelationshipCharacteristics.None);
        var body = PairBody(Dog, Dog, Instance("IsAssignableFrom"));

        var rewritten = Rule(body, relationships, same: true).Rewrite(body);

        Assert.Equal(new CilOperand.ConstantI4(1), rewritten.Instructions[4].Operand);
        Assert.Empty(relationships.Asked);
    }

    [Fact]
    public void ObjectIsAssignableFromAnInterface()
    {
        var relationships = new Relationships(TypeRelationshipCharacteristics.None);
        var body = PairBody(Object, Walker, Instance("IsAssignableFrom"));

        var rewritten = Rule(body, relationships).Rewrite(body);

        Assert.Equal(new CilOperand.ConstantI4(1), rewritten.Instructions[4].Operand);
        Assert.Empty(relationships.Asked);
    }

    [Fact]
    public void ObjectFromAClassIsAskedOfItsRelationships()
    {
        var relationships = new Relationships(TypeRelationshipCharacteristics.Hierarchy);
        var body = PairBody(Object, Dog, Instance("IsAssignableFrom"));

        Rule(body, relationships).Rewrite(body);

        Assert.Equal((Dog, Object), relationships.Asked.Single());
    }

    [Fact]
    public void AnElementCheckedRelationshipIsLeftToTheRunTime()
    {
        var body = PairBody(Animal, CliTypeIdentity.SzArray(Dog), Instance("IsAssignableFrom"));

        Assert.Same(body, Rule(body, new Relationships(TypeRelationshipCharacteristics.ElementChecked)).Rewrite(body));
    }

    public static TheoryData<string> UnanswerablePairs() =>
    [
        "nullable target",
        "open instantiation",
        "generic definition",
        "pointer",
        "by-reference",
        "typedref",
        "array of a generic definition",
    ];

    [Theory]
    [MemberData(nameof(UnanswerablePairs))]
    public void APairTheRunTimeAnswersOtherwiseIsLeftToIt(string pair)
    {
        var nullable = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(CoreLib, "System", "Nullable`1", true), [Int32]);
        var (target, candidate) = pair switch
        {
            "nullable target" => (nullable, Int32),
            "open instantiation" => (Animal, CliTypeIdentity.GenericInstantiation(ListDefinition, [CliTypeIdentity.GenericParameter(false, 0)])),
            "generic definition" => (ListDefinition, Dog),
            "pointer" => (Animal, CliTypeIdentity.UnmanagedPointer(Int32)),
            "by-reference" => (CliTypeIdentity.ManagedByReference(Dog), Dog),
            "typedref" => (Object, CliTypeIdentity.Primitive("typedref", CliValueKind.ValueType)),
            _ => (Object, CliTypeIdentity.SzArray(ListDefinition)),
        };
        var body = PairBody(target, candidate, Instance("IsAssignableFrom"));

        Assert.Same(body, Rule(body, new Relationships(TypeRelationshipCharacteristics.Hierarchy)).Rewrite(body));
    }

    [Fact]
    public void ClosedInstantiationsArraysAndPrimitivesAreAnswered()
    {
        var closed = CliTypeIdentity.GenericInstantiation(ListDefinition, [Dog]);
        var relationships = new Relationships(TypeRelationshipCharacteristics.Hierarchy);
        foreach (var candidate in new[] { closed, CliTypeIdentity.SzArray(Dog), CliTypeIdentity.Array(Int32, 2), CliTypeIdentity.FromStackKind(CliValueKind.I4) })
        {
            var body = PairBody(Object, candidate, Instance("IsAssignableFrom"));

            Assert.Equal(new CilOperand.ConstantI4(1), Rule(body, relationships).Rewrite(body).Instructions[4].Operand);
        }
    }

    public static TheoryData<string> OtherCalls() =>
    [
        "static",
        "other name",
        "other type",
        "two parameters",
        "unresolved",
        "not a call",
    ];

    [Theory]
    [MemberData(nameof(OtherCalls))]
    public void AnyOtherCallIsLeftAsWritten(string call)
    {
        var instruction = call switch
        {
            "static" => Instruction(4, CilOperation.Call, new CilOperand.MethodInstance(Method("IsAssignableFrom", isStatic: true))),
            "other name" => Instruction(4, CilOperation.CallVirtual, new CilOperand.MethodInstance(Method("IsSubclassOf"))),
            "other type" => Instruction(4, CilOperation.CallVirtual, new CilOperand.MethodInstance(Method("IsAssignableFrom", declaringType: TypeKey))),
            "two parameters" => Instruction(4, CilOperation.CallVirtual, new CilOperand.MethodInstance(Method("IsAssignableFrom", parameters: 2))),
            "unresolved" => Instruction(4, CilOperation.CallVirtual, new CilOperand.None()),
            _ => Instruction(4, CilOperation.CompareEqual),
        };
        var body = PairBody(Animal, Dog, instruction);

        Assert.Same(body, Rule(body, new Relationships(TypeRelationshipCharacteristics.Hierarchy)).Rewrite(body));
    }

    [Fact]
    public void ABodyWithoutTypeObjectsIsReturnedWithoutBuildingItsGraph()
    {
        var body = Body(Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Instruction(1, CilOperation.Return));
        var rule = new ClosedTypeAssignabilityRewriter(new UnbuiltGraph(), new MethodFacts(), new Symbols(), new Definitions(),
            new Relationships(TypeRelationshipCharacteristics.Hierarchy), new TypeComparison(null), new NullableTypeResolver());

        Assert.Same(body, rule.Rewrite(body));
    }

    [Fact]
    public void DoesNotConsumeInputsAcrossBlockEntries()
    {
        var body = PairBody(Animal, Dog, Instance("IsAssignableFrom"));
        body = body with { Instructions = body.Instructions.Add(Instruction(6, CilOperation.Branch, new CilOperand.BranchTarget(2))) };

        Assert.Same(body, Rule(body, new Relationships(TypeRelationshipCharacteristics.Hierarchy)).Rewrite(body));
    }

    [Fact]
    public void FoldsAPairAfterNopsAndLeavesTheNopsInPlace()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Animal)),
            Instruction(1, CilOperation.Nop),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Dog)),
            Instruction(4, CilOperation.MaterializeType),
            Instance("IsAssignableFrom") with { Offset = 5, NextOffset = 6 },
            Instruction(6, CilOperation.Return));

        var rewritten = Rule(body, new Relationships(TypeRelationshipCharacteristics.Hierarchy)).Rewrite(body);

        Assert.Equal(7, rewritten.Instructions.Length);
        Assert.Equal(new CilOperand.ConstantI4(1), rewritten.Instructions[5].Operand);
        Assert.All(rewritten.Instructions.Take(5), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
    }

    [Fact]
    public void RejectsMissingDependenciesAndBody()
    {
        var body = PairBody(Animal, Dog, Instance("IsAssignableFrom"));
        var graph = Graph(body);
        var calls = new MethodFacts();
        var symbols = new Symbols();
        var definitions = new Definitions();
        var relationships = new Relationships(TypeRelationshipCharacteristics.None);
        var types = new TypeComparison(null);
        var nullables = new NullableTypeResolver();
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeAssignabilityRewriter(null!, calls, symbols, definitions, relationships, types, nullables));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeAssignabilityRewriter(graph, null!, symbols, definitions, relationships, types, nullables));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeAssignabilityRewriter(graph, calls, null!, definitions, relationships, types, nullables));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeAssignabilityRewriter(graph, calls, symbols, null!, relationships, types, nullables));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeAssignabilityRewriter(graph, calls, symbols, definitions, null!, types, nullables));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeAssignabilityRewriter(graph, calls, symbols, definitions, relationships, null!, nullables));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeAssignabilityRewriter(graph, calls, symbols, definitions, relationships, types, null!));
        Assert.Throws<ArgumentNullException>(() => new ClosedTypeAssignabilityRewriter(graph, calls, symbols, definitions, relationships, types, nullables).Rewrite(null!));
    }

    private static ClosedTypeAssignabilityRewriter Rule(CilMethodBody body, Relationships relationships, bool? same = false) =>
        new(Graph(body), new MethodFacts(), new Symbols(), new Definitions(), relationships, new TypeComparison(same), new NullableTypeResolver());

    private static CilInstruction Instance(string name) =>
        Instruction(4, CilOperation.CallVirtual, new CilOperand.MethodInstance(Method(name)));

    private static MethodInstanceModel Method(string name, bool isStatic = false, EntityKey? declaringType = null, int parameters = 1)
    {
        var kinds = Enumerable.Repeat(CliValueKind.ManagedReference, parameters).ToArray();
        var signature = MethodSignatureModel.Create(CliValueKind.I4, kinds);
        return new(new(new(CoreLib, 0x06000100), declaringType ?? SystemTypeKey, name, isStatic, signature, parameters), Object, [], signature);
    }

    private static CilMethodBody PairBody(CliTypeIdentity first, CliTypeIdentity second, CilInstruction call) => Body(
        Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(first)),
        Instruction(1, CilOperation.MaterializeType),
        Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(second)),
        Instruction(3, CilOperation.MaterializeType),
        call,
        Instruction(5, CilOperation.Return));

    private sealed class Relationships(TypeRelationshipCharacteristics characteristics) : ITypeRelationshipClassifier
    {
        internal List<(CliTypeIdentity Candidate, CliTypeIdentity Target)> Asked { get; } = [];

        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target)
        {
            Asked.Add((candidate, target));
            return new(characteristics);
        }
    }

    private sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key == SystemTypeKey ? "System.Type" : "Fixture.Helpers";

        public string Format(MethodDefinitionModel method) => method.Name;
    }

    // Walker is an interface, List`1 has one generic parameter, Object is System.Object.
    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            var named = identity.Shape == CliTypeShape.GenericInstantiation ? identity.ElementType! : identity;
            var (ns, name) = named == Object ? ("System", "Object") : ("Fixture", named.CanonicalName);
            return new TypeDefinitionModel(TypeKey, ns, name, false, [], [])
            {
                IsInterface = named == Walker,
                GenericArity = named == ListDefinition ? 1 : 0,
            };
        }
    }

    private sealed class UnbuiltGraph : NetWasm.Compiler.ControlFlow.IControlFlowGraphBuilder
    {
        public NetWasm.Compiler.ControlFlow.ControlFlowGraph Build(CilMethodBody body) => throw new InvalidOperationException("built");
    }
}
