// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// Methods, loops and entry stacks for the loop actors' tests, built as the optimizer builds them, and a program with
// two static fields: one of a type with an initializer, one of a type without.
internal static class LoopFixture
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    public static readonly EntityKey InitializedType = new(Assembly, 0x02000002);
    public static readonly EntityKey PlainType = new(Assembly, 0x02000003);
    public static readonly EntityKey InitializedField = new(Assembly, 0x04000001);
    public static readonly EntityKey PlainField = new(Assembly, 0x04000002);
    // A value type, whose instance methods' `this` is an address.
    public static readonly EntityKey ValueType = new(Assembly, 0x02000004);
    // static int Next(), a call whose result is no bound the loop actors read.
    public static readonly EntityKey Next = new(Assembly, 0x06000002);
    private static readonly MethodDefinitionModel StaticConstructor =
        new(new(Assembly, 0x06000012), InitializedType, ".cctor", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
    private static readonly MethodDefinitionModel NextMethod =
        new(Next, PlainType, "Next", true, MethodSignatureModel.Create(CliValueKind.I4), 1);

    // static int Run(int, int) with four int locals.
    public static CilMethodBody Body(CilBuilder code)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.I4);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 2);
        ImmutableArray<CliTypeIdentity> locals = [.. Enumerable.Repeat(CliTypeIdentity.Primitive("i4", CliValueKind.I4), 4)];
        return new(method, 8, [.. locals.Select(local => local.StackKind)], code.Build()) { LocalSignatureTypes = locals };
    }

    public static LoopMethod Method(CilMethodBody body)
    {
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var dominators = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()).Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var starts = graph.Blocks.Select(block => CilInstructionIndex.Of(body.Instructions, block.Instructions[0])).ToArray();
        return new(body, graph, dominators, starts, Producers(body, graph));
    }

    // The producers of the body's values, from its validated entry stacks.
    public static StackSlotProducers Producers(CilMethodBody body, ControlFlowGraph graph) =>
        new(body, Validated(graph).InstructionEntryStacks);

    public static StackDictionary Stacks(LoopMethod method) => Validated(method).InstructionEntryStacks;

    public static ValidatedControlFlowGraph Validated(LoopMethod method) => Validated(method.Graph);

    private static ValidatedControlFlowGraph Validated(ControlFlowGraph graph)
    {
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(graph);
    }

    // The method's one loop, with no loops inside it.
    public static NaturalLoop Loop(LoopMethod method)
    {
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var blocks = new ControlFlowNaturalLoopAnalyzer(dominance)
            .Analyze(method.Graph, method.Graph.Entry.Index, method.Graph.ReachableBlocks).Single();
        var header = blocks.Single(block => blocks.All(other => method.Dominators.Dominates(block, other)));
        return new NaturalLoop(header, blocks, new NoBlocks());
    }

    // The index of the body's only instruction of the operation.
    public static int IndexOf(CilMethodBody body, CilOperation operation) =>
        body.Instructions.Select((instruction, index) => (instruction, index)).Single(pair => pair.instruction.Operation == operation).index;

    private sealed class NoBlocks : IMembership<int>
    {
        public bool Contains(int item) => false;
    }

    public sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => key == InitializedType
            ? new(key, "Fixture", "Initialized", false, [InitializedField], [StaticConstructor.Key])
            : key == ValueType
                ? new(key, "Fixture", "Point", true, [], [])
                : new(key, "Fixture", "Plain", false, [PlainField], []);

        public FieldDefinitionModel GetField(EntityKey key) => key == InitializedField
            ? new(key, InitializedType, "Value", CliValueKind.I4, true)
            : new(key, PlainType, "Value", CliValueKind.I4, true);

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new[] { StaticConstructor, NextMethod }.Single(method => method.Key == key);
    }
}
