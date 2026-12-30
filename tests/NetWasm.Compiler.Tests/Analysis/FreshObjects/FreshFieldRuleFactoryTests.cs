// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshFieldRuleFactoryTests
{
    private static readonly FieldInstanceModel Target = Field(8, "_target", Pair);
    private static readonly FieldInstanceModel MethodId = Field(9, "MethodId", Int32);

    // One constructor, which stores its argument to a field, of a class whose fields' definitions are found by key.
    private sealed class Program(FieldInstanceModel stored) : ICalleeMethodBodyReader, IMethodInitializationTriggerClassifier, IConstantGetterReader, IFieldRepository,
        ITypeFinder, IDelegateMethodClassifier
    {
        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            body = Body(new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 1)
                .Access(CilOperation.StoreField, stored).Return());
            return true;
        }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new NotSupportedException();

        public bool Classify(MethodDefinitionModel method) => false;

        public CilInstruction? Read(MethodInstanceModel getter) => null;

        public FieldDefinitionModel GetField(EntityKey key) =>
            key == Target.Definition.Key ? Target.Definition : key == MethodId.Definition.Key ? MethodId.Definition : stored.Definition;

        public TypeDefinitionModel FindType(string fullName, string feature) =>
            new(PairKey, "System", "Delegate", false, [Target.Definition.Key, MethodId.Definition.Key], []);

        // The one delegate class.
        public DelegateMethodKind Classify(MethodInstanceModel method) =>
            method.DeclaringType == Other ? DelegateMethodKind.Constructor : DelegateMethodKind.None;
    }

    private sealed class Exact : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
            new(candidate.Equals(target) ? TypeRelationshipCharacteristics.Hierarchy : TypeRelationshipCharacteristics.None);
    }

    // The delegate class Other derives from the one whose fields are read, as every class of Pair's fields is.
    private sealed class Bases : IBaseTypeResolver
    {
        public CliTypeIdentity? Resolve(CliTypeIdentity type) => type == Other ? Pair : null;
    }

    private static readonly TypeDefinitionModel[] Classes =
    [
        new(PairKey, "Fixture", "Pair", false, [], []),
        new(new(PairKey.Assembly, 0x02000003), "Fixture", "Other", false, [], []),
    ];

    private static IMethodRewriteRule Rule(FieldInstanceModel stored)
    {
        var program = new Program(stored);
        var types = new FakeTypes(Classes);
        return FreshFieldRuleFactory.Create(new ControlFlowGraphBuilderFactory().Create(), program, new OperandMethodResolver(), types, program,
            program, program, types, new Exact(), new FakeFinalizers(), new Bases(), program, program);
    }

    // Locals 0 to 2 hold one object. A read of the field it is stored to is a load of the one declared as the field is.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, null)]
    public void AnObjectIsReadFromASlotOfTheFieldsType(int declared, int? expected)
    {
        var body = Body(new CilBuilder().Op(CilOperation.LoadNull).New(0, Constructor(1, Link.FieldType)).Load(0).Op(CilOperation.Duplicate)
            .Local(CilOperation.StoreLocal, 1).Local(CilOperation.StoreLocal, 2)
            .Load(0).New(3, Constructor(1, Link.FieldType))
            .Load(3).Access(CilOperation.LoadField, Link).Op(CilOperation.Pop).Return());
        body = body with
        {
            Locals = [.. Enumerable.Repeat(CliValueKind.ManagedReference, 4)],
            LocalSignatureTypes = [.. Enumerable.Range(0, 4).Select(slot => slot == declared && slot < 3 ? Link.FieldType : Other)],
        };

        var rewritten = Rule(Link).Rewrite(body).Instructions;
        var read = Enumerable.Range(0, rewritten.Length)
            .Where(index => rewritten[index].Operation == CilOperation.Pop && index > 0 && rewritten[index - 1].Operation == CilOperation.LoadLocal &&
                rewritten[index - 1].Operand is CilOperand.Index { Value: 3 })
            .Select(index => (int?)((CilOperand.Index)rewritten[index + 1].Operand).Value).SingleOrDefault();

        Assert.Equal(expected, read);
        Assert.Equal(expected is null, rewritten.Any(static instruction => instruction.Operation == CilOperation.LoadField));
    }

    // A delegate's target is the object it was made over.
    [Fact]
    public void ADelegatesTargetIsRead()
    {
        var address = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
        var body = Body(new CilBuilder().Op(CilOperation.LoadInt32, 5).New(0, Constructor(1, Int32))
            .Load(0).Op(CilOperation.LoadFunction, new CilOperand.MethodInstance(Method(2, "Run", isStatic: false, Pair)))
            .New(1, Method(3, ".ctor", isStatic: false, Other, Pair, address))
            .Load(1).Access(CilOperation.LoadField, Target).Access(CilOperation.LoadField, First).Op(CilOperation.Pop).Return());

        var rewritten = Rule(First).Rewrite(Rule(First).Rewrite(body)).Instructions;

        Assert.DoesNotContain(rewritten, static instruction => instruction.Operation == CilOperation.LoadField);
        Assert.Equal(2, rewritten.Count(static instruction => instruction.Operand is CilOperand.ConstantI4 { Value: 5 }));
    }

    [Fact]
    public void TheRuleReadsAConstructorsStoreAndALaterOne()
    {
        var rule = Rule(First);
        var body = Body(new CilBuilder().Op(CilOperation.LoadInt32, 5).New(0, Constructor(1, Int32))
            .Load(0).Access(CilOperation.LoadField, First).Op(CilOperation.Pop)
            .Load(0).Op(CilOperation.LoadInt32, 6).Access(CilOperation.StoreField, First)
            .Load(0).Access(CilOperation.LoadField, First).Op(CilOperation.Pop).Return());

        Assert.Equal([5, 5, 6, 6], rule.Rewrite(body).Instructions
            .Where(static instruction => instruction.Operation == CilOperation.LoadInt32)
            .Select(static instruction => ((CilOperand.ConstantI4)instruction.Operand).Value));
    }
}
