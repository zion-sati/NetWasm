// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

public sealed class StaticTypeObjectRewriterTests
{
    private static readonly CliTypeIdentity Shade = CliTypeIdentity.Named(Assembly, "Fixture", "Shade", true);
    private static readonly CliTypeIdentity Leaf = CliTypeIdentity.Named(Assembly, "Fixture", "Leaf", false);
    private static readonly CliTypeIdentity Text =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    // typeof's token and materialization share a block, so the materialization names the type.
    [Fact]
    public void TypeofNamesItsTypeWithinOneBlock()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Shade)),
            Instruction(1, CilOperation.Nop),
            Instruction(2, CilOperation.MaterializeType),
            Instruction(3, CilOperation.Return));

        var result = new ConstantTypeMaterializationRewriter(Graph(body)).Rewrite(body);

        Assert.Equal(new CilOperand.TypeIdentity(Shade), result.Instructions[2].Operand);
        Assert.True(CilTypeMaterialization.IsConstant(result.Instructions[2]));
    }

    // c ? typeof(A) : typeof(B) reaches one materialization from two tokens.
    [Fact]
    public void AMaterializationTwoTokensReachStaysDynamic()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Shade)),
            Instruction(3, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            Instruction(4, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Leaf)),
            Instruction(5, CilOperation.MaterializeType),
            Instruction(6, CilOperation.Return));

        var result = new ConstantTypeMaterializationRewriter(Graph(body)).Rewrite(body);

        Assert.Same(body, result);
    }

    // A value boxed from a constant, local or argument has the box's type, so
    // GetType becomes typeof and the box goes.
    [Theory]
    [InlineData(CilOperation.LoadInt32)]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.LoadArgument)]
    public void GetTypeOnABoxedValueBecomesTypeof(CilOperation value)
    {
        var body = Body(
            Instruction(0, value, value == CilOperation.LoadInt32 ? new CilOperand.ConstantI4(1) : new CilOperand.Index(0)),
            Instruction(1, CilOperation.Box, new CilOperand.TypeIdentity(Shade)),
            Instruction(2, CilOperation.GetObjectType),
            Instruction(3, CilOperation.Return));

        var result = Rule(body).Rewrite(body);

        Assert.Equal(
            [CilOperation.Nop, CilOperation.LoadTypeToken, CilOperation.MaterializeType, CilOperation.Return],
            result.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.TypeIdentity(Shade), result.Instructions[1].Operand);
    }

    // A boxed nullable is its value's type or null, and a static field load may
    // run a type initializer, so both keep the runtime lookup.
    [Theory]
    [InlineData(true, CilOperation.LoadArgument)]
    [InlineData(false, CilOperation.LoadStaticField)]
    public void GetTypeOnANullableOrObservedBoxStaysDynamic(bool nullable, CilOperation value)
    {
        var boxed = nullable
            ? CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [Shade])
            : Shade;
        var body = Body(
            Instruction(0, value, value == CilOperation.LoadArgument
                ? new CilOperand.Index(0)
                : new CilOperand.FieldInstance(Field(Shade))),
            Instruction(1, CilOperation.Box, new CilOperand.TypeIdentity(boxed)),
            Instruction(2, CilOperation.GetObjectType),
            Instruction(3, CilOperation.Return));

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    // A string, a sealed class or a new object can have one type only; the
    // receiver keeps its null check and GetType names that type.
    [Theory]
    [InlineData("string")]
    [InlineData("sealed field")]
    [InlineData("new object")]
    [InlineData("sealed field definition")]
    [InlineData("sealed instance field")]
    [InlineData("sealed result")]
    [InlineData("sealed local")]
    public void GetTypeOnAReceiverOfOneTypeNamesIt(string receiver)
    {
        var facts = new MethodFacts { Definition = new(TypeKey, "Fixture", "Leaf", false, [], []) { IsSealed = true } };
        facts.Fields[Field(Leaf).Definition.Key] = Field(Leaf).Definition;
        var constructor = new MethodInstanceModel(Method(2).Definition with { IsStatic = false, Name = ".ctor" }, Leaf, [],
            MethodSignatureModel.Create(CliValueKind.Void));
        var (load, expected) = receiver switch
        {
            "string" => (Instruction(0, CilOperation.LoadString, new CilOperand.UserString("text")), Text),
            "sealed field" => (Instruction(0, CilOperation.LoadStaticField, new CilOperand.FieldInstance(Field(Leaf))), Leaf),
            "sealed field definition" => (Instruction(0, CilOperation.LoadStaticField, new CilOperand.Entity(Field(Leaf).Definition.Key)), Leaf),
            "sealed instance field" => (Instruction(0, CilOperation.LoadField, new CilOperand.FieldInstance(Field(Leaf))), Leaf),
            "sealed result" => (Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(new(Method(3).Definition, Owner, [],
                MethodSignatureModel.Create(CliValueKind.ManagedReference) with { ReturnSignatureType = Leaf }))), Leaf),
            "sealed local" => (Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0)), Leaf),
            _ => (Instruction(0, CilOperation.NewObject, new CilOperand.MethodInstance(constructor)), Leaf),
        };
        var body = Body(load, Instruction(1, CilOperation.GetObjectType), Instruction(2, CilOperation.Return)) with
        { LocalSignatureTypes = [Leaf] };

        var result = Rule(body, facts).Rewrite(body);

        Assert.Equal(load, result.Instructions[0]);
        Assert.Equal(new CilOperand.ExactType(expected), result.Instructions[1].Operand);
        Assert.True(CilTypeMaterialization.IsExactObjectType(result.Instructions[1]));
    }

    // A constructor or call the rule cannot resolve, a new value or array, an
    // open type and a local the signature does not describe name no type.
    [Theory]
    [InlineData("unresolved constructor")]
    [InlineData("value constructor")]
    [InlineData("array constructor")]
    [InlineData("open constructor")]
    [InlineData("unresolved call")]
    [InlineData("undescribed local")]
    public void GetTypeOnAReceiverOfNoKnownTypeStaysDynamic(string receiver)
    {
        var facts = new MethodFacts { Definition = new(TypeKey, "Fixture", "Leaf", false, [], []) { IsSealed = true } };
        MethodInstanceModel Constructor(CliTypeIdentity type) => new(
            Method(2).Definition with { IsStatic = false, Name = ".ctor" }, type, [], MethodSignatureModel.Create(CliValueKind.Void));
        var load = receiver switch
        {
            "unresolved constructor" => Instruction(0, CilOperation.NewObject, new CilOperand.Entity(Method(2).Definition.Key)),
            "value constructor" => Instruction(0, CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(Shade))),
            "array constructor" => Instruction(0, CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(CliTypeIdentity.SzArray(Leaf)))),
            "open constructor" => Instruction(0, CilOperation.NewObject, new CilOperand.MethodInstance(Constructor(
                CliTypeIdentity.GenericInstantiation(Leaf, [CliTypeIdentity.GenericParameter(method: false, 0)])))),
            "unresolved call" => Instruction(0, CilOperation.Call, new CilOperand.Entity(Method(2).Definition.Key)),
            _ => Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0)),
        };
        var body = Body(load, Instruction(1, CilOperation.GetObjectType), Instruction(2, CilOperation.Return));

        Assert.Same(body, Rule(body, facts).Rewrite(body));
    }

    // A field of an unsealed class may hold a derived object.
    [Fact]
    public void GetTypeOnAnUnsealedFieldStaysDynamic()
    {
        var body = Body(
            Instruction(0, CilOperation.LoadStaticField, new CilOperand.FieldInstance(Field(Leaf))),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.Return));

        Assert.Same(body, Rule(body).Rewrite(body));
    }

    // A sealed type of a variant parameter can hold another instantiation of it where the argument is a reference type, as a
    // Func<object> holds a Func<string>; variance never relates value types.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GetTypeOnASealedVariantTypeNamesItOnlyOverAValueType(bool value)
    {
        var facts = new MethodFacts
        {
            Definition = new(TypeKey, "Fixture", "Leaf", false, [], [])
            {
                IsSealed = true,
                GenericArity = 1,
                GenericParameterVariances = [CliGenericVariance.Covariant],
            },
        };
        var type = CliTypeIdentity.GenericInstantiation(Leaf, [value ? Shade : Text]);
        var body = Body(
            Instruction(0, CilOperation.LoadStaticField, new CilOperand.FieldInstance(Field(type))),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.Return));

        var rewritten = Rule(body, facts).Rewrite(body);

        if (value) Assert.Equal(new CilOperand.ExactType(type), rewritten.Instructions[1].Operand);
        else Assert.Same(body, rewritten);
    }

    // Only the dynamic forms allocate a Type object; a receiver of one type can still be null.
    [Fact]
    public void StaticTypeObjectsAreNotSafepoints()
    {
        var dynamicType = Instruction(0, CilOperation.MaterializeType);
        var constant = Instruction(0, CilOperation.MaterializeType, new CilOperand.TypeIdentity(Shade));
        var objectType = Instruction(0, CilOperation.GetObjectType);
        var exact = Instruction(0, CilOperation.GetObjectType, new CilOperand.ExactType(Leaf));

        Assert.True(new UnconditionalSafepointClassifier().RequiresRootDecision(dynamicType));
        Assert.True(new UnconditionalSafepointClassifier().RequiresRootDecision(objectType));
        Assert.False(new UnconditionalSafepointClassifier().RequiresRootDecision(constant));
        Assert.False(new UnconditionalSafepointClassifier().RequiresRootDecision(exact));
        Assert.True(new ExceptionalTransferClassifier().MayTransfer(dynamicType));
        Assert.False(new ExceptionalTransferClassifier().MayTransfer(constant));
        Assert.True(new ExceptionalTransferClassifier().MayTransfer(exact));
    }

    // A generic method's local is typed by the instantiation, and a body without GetType is returned as it is.
    [Fact]
    public void GetTypeInAGenericMethodNamesTheInstantiationsType()
    {
        var facts = new MethodFacts { Definition = new(TypeKey, "Fixture", "Leaf", false, [], []) { IsSealed = true } };
        var body = Body(Instruction(0, CilOperation.LoadLocal, new CilOperand.Index(0)), Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.Return)) with
        {
            LocalSignatureTypes = [CliTypeIdentity.GenericParameter(method: true, 0)],
            MethodInstance = Method() with { MethodArguments = [Leaf] },
        };
        var plain = Body(Instruction(0, CilOperation.Return));

        Assert.Equal(new CilOperand.ExactType(Leaf), Rule(body, facts).Rewrite(body).Instructions[1].Operand);
        Assert.Same(plain, Rule(plain, facts).Rewrite(plain));
    }

    [Fact]
    public void ItsServicesAndBodyAreRequired()
    {
        var body = Body(new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None()));
        var graphs = Graph(body);
        var facts = new MethodFacts();
        var soleTypes = new SoleRuntimeTypeClassifier(facts);
        var nullables = new NullableTypeResolver();

        Assert.Throws<ArgumentNullException>(() => new ExactObjectTypeRewriter(null!, facts, facts, soleTypes, nullables));
        Assert.Throws<ArgumentNullException>(() => new ExactObjectTypeRewriter(graphs, null!, facts, soleTypes, nullables));
        Assert.Throws<ArgumentNullException>(() => new ExactObjectTypeRewriter(graphs, facts, null!, soleTypes, nullables));
        Assert.Throws<ArgumentNullException>(() => new ExactObjectTypeRewriter(graphs, facts, facts, null!, nullables));
        Assert.Throws<ArgumentNullException>(() => new ExactObjectTypeRewriter(graphs, facts, facts, soleTypes, null!));
        Assert.Throws<ArgumentNullException>(() => Rule(body, facts).Rewrite(null!));
    }

    private static ExactObjectTypeRewriter Rule(CilMethodBody body, MethodFacts? facts = null)
    {
        facts ??= new MethodFacts();
        return new(Graph(body), facts, facts, new SoleRuntimeTypeClassifier(facts), new NullableTypeResolver());
    }

    private static FieldInstanceModel Field(CliTypeIdentity type) => new(
        new FieldDefinitionModel(new(Assembly, 0x04000001), TypeKey, "s_value", type.StackKind, true) { SignatureType = type },
        Owner,
        type);
}
