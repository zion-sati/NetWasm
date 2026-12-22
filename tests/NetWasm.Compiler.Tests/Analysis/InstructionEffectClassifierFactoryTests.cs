// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A body with neither a call to a method its EffectFreeCallees names nor a field read, a field's address or an array's
// length gets the inner classifier itself; one that names effect-free callees gets the call decorator over it; one with
// such a read gets the read decorator on top, with the plan the null check planner makes of that body, and the planner
// is asked only then.
public sealed class InstructionEffectClassifierFactoryTests
{
    private static readonly AssemblyIdentity Assembly = new("FactoryFixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixture", "Reads", false);
    private static readonly CilOperand Field = new CilOperand.Entity(new EntityKey(Assembly, 0x04000001));
    private static readonly MethodInstanceModel Run = Method(1, [Object, Int32]);
    private static readonly MethodInstanceModel Free = Method(2, [Int32, Int32]);

    public static TheoryData<CilOperation> Reads() =>
        [CilOperation.LoadField, CilOperation.LoadFieldAddress, CilOperation.LoadArrayLength];

    [Fact]
    public void BodyWithoutCalleesOrReadsGetsTheInnerClassifier()
    {
        var inner = new Observable();
        var planner = new FixedPlanner([]);

        Assert.Same(inner, Factory(inner, planner).For(Validated([Arg(1), Op(CilOperation.Return)])));
        Assert.Empty(planner.Asked);
    }

    [Fact]
    public void BodyNamingEffectFreeCalleesGetsTheCallDecorator()
    {
        var inner = new Observable();
        var planner = new FixedPlanner([]);
        var validated = Validated([Arg(1), Arg(1), Call(Free), Op(CilOperation.Return)], [Free.CanonicalName]);

        var effects = Factory(inner, planner).For(validated);

        Assert.IsType<EffectFreeCallEffectClassifier>(effects);
        Assert.Equal(InstructionEffect.None, effects.Classify(validated.Graph.MethodBody.Instructions, validated.InstructionEntryStacks, 2, 0));
        Assert.Empty(inner.Asked);
        Assert.Empty(planner.Asked);
    }

    [Theory]
    [MemberData(nameof(Reads))]
    public void BodyWithAReadGetsTheReadDecoratorWithItsPlan(CilOperation read)
    {
        var inner = new Observable();
        var planner = new FixedPlanner([1]);
        var validated = Validated([Arg(0), (read, read == CilOperation.LoadArrayLength ? null : Field), Op(CilOperation.Pop), Int(0),
            Op(CilOperation.Return)]);

        var effects = Factory(inner, planner).For(validated);

        Assert.IsType<NonThrowingReadEffectClassifier>(effects);
        Assert.Equal(InstructionEffect.None, effects.Classify(validated.Graph.MethodBody.Instructions, validated.InstructionEntryStacks, 1, 0));
        Assert.Equal(InstructionEffect.Observable, effects.Classify(validated.Graph.MethodBody.Instructions, validated.InstructionEntryStacks, 0, 0));
        Assert.Equal([0], inner.Asked);
        Assert.Equal([validated], planner.Asked);
    }

    [Fact]
    public void BodyWithBothGetsBothDecorators()
    {
        var inner = new Observable();
        var planner = new FixedPlanner([4]);
        var validated = Validated([Arg(1), Arg(1), Call(Free), Arg(0), (CilOperation.LoadField, Field), Op(CilOperation.Add),
            Op(CilOperation.Return)], [Free.CanonicalName]);
        var instructions = validated.Graph.MethodBody.Instructions;

        var effects = Factory(inner, planner).For(validated);

        Assert.Equal(InstructionEffect.None, effects.Classify(instructions, validated.InstructionEntryStacks, 2, 0));
        Assert.Equal(InstructionEffect.None, effects.Classify(instructions, validated.InstructionEntryStacks, 4, 0));
        Assert.Empty(inner.Asked);
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var inner = new Observable();
        var planner = new FixedPlanner([]);
        Assert.Throws<ArgumentNullException>(() => new InstructionEffectClassifierFactory(null!, new DirectCallReader(), planner));
        Assert.Throws<ArgumentNullException>(() => new InstructionEffectClassifierFactory(inner, null!, planner));
        Assert.Throws<ArgumentNullException>(() => new InstructionEffectClassifierFactory(inner, new DirectCallReader(), null!));
        Assert.Throws<ArgumentNullException>(() => Factory(inner, planner).For(null!));
    }

    private static InstructionEffectClassifierFactory Factory(IInstructionEffectClassifier inner, IObjectNullCheckPlanner planner) =>
        new(inner, new DirectCallReader(), planner);

    // static int Run(object, int), validated.
    private static ValidatedControlFlowGraph Validated((CilOperation Operation, CilOperand? Operand)[] code,
        ImmutableHashSet<string>? effectFreeCallees = null)
    {
        var body = new CilMethodBody(Run.Definition, 8, [],
            [.. code.Select(static (instruction, index) =>
                new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand ?? new CilOperand.None()))])
        {
            MethodInstance = Run,
            EffectFreeCallees = effectFreeCallees ?? [],
        };
        var repository = new Repository();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(repository, repository, repository)
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
    }

    private static MethodInstanceModel Method(int token, CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(Int32, [.. parameters]);
        return new(new MethodDefinitionModel(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), $"M{token}", true, signature, 1),
            Owner, [], signature);
    }

    private static (CilOperation, CilOperand?) Arg(int index) => (CilOperation.LoadArgument, new CilOperand.Index(index));

    private static (CilOperation, CilOperand?) Int(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static (CilOperation, CilOperand?) Op(CilOperation operation) => (operation, null);

    private static (CilOperation, CilOperand?) Call(MethodInstanceModel method) => (CilOperation.Call, new CilOperand.MethodInstance(method));

    // Every instruction is observable; records the indices it was asked about, in order.
    private sealed class Observable : IInstructionEffectClassifier
    {
        public List<int> Asked { get; } = [];

        public InstructionEffect Classify(ImmutableArray<CilInstruction> instructions, StackDictionary entryStacks, int index, int blockStart)
        {
            Asked.Add(index);
            return InstructionEffect.Observable;
        }
    }

    // Plans the given offsets for every body; records the bodies it was asked about.
    private sealed class FixedPlanner(ImmutableHashSet<int> plan) : IObjectNullCheckPlanner
    {
        public List<ValidatedControlFlowGraph> Asked { get; } = [];

        public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow)
        {
            Asked.Add(controlFlow);
            return plan;
        }
    }

    // One instance int field.
    private sealed class Repository : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Fixture", key.ToString(), false, [], []);

        public FieldDefinitionModel GetField(EntityKey key) => new(key, new(Assembly, 0x02000001), "Value", CliValueKind.I4, false);

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
