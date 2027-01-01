// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

// Small bodies over a class Node with an enum field, for the value set analysis's tests.
internal static class ValueFlowFixtures
{
    private static readonly AssemblyIdentity Assembly = new("Values");

    public static readonly CliTypeIdentity NoResult = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    public static readonly CliTypeIdentity AnyObject = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4, isValueType: true);
    public static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4, isValueType: true);
    public static readonly CliTypeIdentity Kind = Enum("Kind");
    public static readonly CliTypeIdentity Small = Enum("Small");
    public static readonly CliTypeIdentity Program = CliTypeIdentity.Named(Assembly, "Test", "Program", false);
    public static readonly CliTypeIdentity Node = CliTypeIdentity.Named(Assembly, "Test", "Node", false);
    public static readonly CliTypeIdentity Leaf = CliTypeIdentity.Named(Assembly, "Test", "Leaf", false);
    public static readonly CliTypeIdentity Face = CliTypeIdentity.Named(Assembly, "Test", "Face", false);
    public static readonly CliTypeIdentity Callback = CliTypeIdentity.Named(Assembly, "Test", "Callback", false);

    public static readonly FieldInstanceModel KindField = Field(1, Node, "Kind", Kind);
    public static readonly FieldInstanceModel StaticKind = Field(2, Node, "Default", Kind, isStatic: true);
    public static readonly FieldInstanceModel NumberField = Field(3, Node, "Number", Int);
    public static readonly FieldInstanceModel NextField = Field(4, Node, "Next", Node);

    public static readonly MethodInstanceModel Main = Method(1, "Main", Program, isStatic: true, NoResult);
    public static readonly MethodInstanceModel Take = Method(2, "Take", Program, isStatic: true, Kind, Kind);
    public static readonly MethodInstanceModel Make = Method(3, ".ctor", Node, isStatic: false, NoResult, Kind);
    public static readonly MethodInstanceModel Read = Method(4, "Read", Node, isStatic: false, Kind, Kind) is var read
        ? read with { Definition = read.Definition with { IsVirtual = true } }
        : throw new InvalidOperationException();
    public static readonly MethodInstanceModel LeafRead = Method(5, "Read", Leaf, isStatic: false, Kind, Kind);
    public static readonly MethodInstanceModel MakeLeaf = Method(6, ".ctor", Leaf, isStatic: false, NoResult);
    public static readonly MethodInstanceModel Invoke = Method(7, "Invoke", Callback, isStatic: false, Kind, Kind);

    public static MethodInstanceModel Method(int token, string name, CliTypeIdentity declaring, bool isStatic,
        CliTypeIdentity returns, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(returns, [.. parameters]);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), name, isStatic, signature, 1), declaring, [], signature);
    }

    public static FieldInstanceModel Field(int token, CliTypeIdentity declaring, string name, CliTypeIdentity type, bool isStatic = false) =>
        new(new FieldDefinitionModel(new(Assembly, 0x04000000 + token), new(Assembly, 0x02000001), name, type, isStatic), declaring, type);

    public static ValueNodeKey NodeOf(FieldInstanceModel field) => new FieldReader().Read(new CilOperand.FieldInstance(field))!.Node;

    // An instruction each, at offsets 0, 1, 2 and so on, with the stack the validator gives each.
    public static ManagedMethodBody Body(MethodInstanceModel method, CliTypeIdentity[] locals, params CilInstruction[] code) =>
        Body(method, locals, [], code);

    public static ManagedMethodBody Body(MethodInstanceModel method, CliTypeIdentity[] locals, ImmutableArray<CilExceptionRegion> regions,
        params CilInstruction[] code)
    {
        var body = new CilMethodBody(method.Definition, 8, [.. locals.Select(static local => local.StackKind)],
            [.. code.Select(static (instruction, offset) => instruction with { Offset = offset, NextOffset = offset + 1 })])
        {
            MethodInstance = method,
            LocalSignatureTypes = [.. locals],
            ExceptionRegions = regions,
        };
        return Validated(method, body);
    }

    public static ManagedMethodBody Validated(MethodInstanceModel method, CilMethodBody body)
    {
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return new(method, new TypedStackValidatorFactory(new StackTypeCompatibilityValidator())
            .Create(new NoTypes(), ValidationTestData.Fields(), ValidationTestData.Methods()).Validate(graph));
    }

    public static CilInstruction Op(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    public static CilInstruction Number(int value) => new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    public static CilInstruction At(CilOperation operation, int index) => new(0, 1, operation, new CilOperand.Index(index));

    public static CilInstruction To(CilOperation operation, int target) => new(0, 1, operation, new CilOperand.BranchTarget(target));

    public static CilInstruction With(CilOperation operation, MethodInstanceModel method) => new(0, 1, operation, new CilOperand.MethodInstance(method));

    public static CilInstruction With(CilOperation operation, FieldInstanceModel field) => new(0, 1, operation, new CilOperand.FieldInstance(field));

    public static CilInstruction With(CilOperation operation, CliTypeIdentity type) => new(0, 1, operation, new CilOperand.TypeIdentity(type));

    // Objects of any class may exist.
    public static IMembership<EntityKey> NoClasses { get; } = Lookups.Of(new HashSet<EntityKey>());

    public static ValueFlowSummarizerFactory Summarizers(ICalledMethodResolver? calls = null, int allowance = TrackedVariables.Allowance,
        IRuntimeIntrinsicRegistry? intrinsics = null) =>
        new(calls ?? new Calls(), new FieldReader(), new ArgumentTypeReader(), new Operands(), new SiteKeys(), new DelegateTypes(),
            new LaterAnsweredQueryClassifier(new ProgramFacts()), intrinsics ?? new NoIntrinsics(), new Definitions(), RunningBodies(intrinsics), allowance);

    public static RunningBodyClassifier RunningBodies(IRuntimeIntrinsicRegistry? intrinsics = null) =>
        new(intrinsics ?? new NoIntrinsics(), new ProgramFacts(), new Markers(null));

    public static IValueFlowSummarizer Summarizer(bool followsReferences = false, params string[] dispatched) =>
        Summarizers().Create(Types(followsReferences), Lookups.NoEntries<string, ManagedMethodBody>(), new Sites(dispatched), NoClasses, followsReferences);

    public static FollowedTypeReader Types(bool followsReferences = false) => new(new Definitions(), followsReferences);

    public static ValueField Named(FieldInstanceModel field) => new(NodeOf(field), field.Definition, field.DeclaringType);

    // The values the body alone puts into the node, with every block running: the nodes it reads start as given.
    public static ValueFlowGraph Flow(ManagedMethodBody body, IValueFlowSummarizer? summarizer = null, params (ValueNodeKey Node, ValueSet Values)[] given)
    {
        var graph = new ValueFlowGraph();
        foreach (var (node, values) in given) graph.Connect(ValueSource.Constant(values), node);
        foreach (var edge in (summarizer ?? Summarizer()).Summarize(body).Blocks.SelectMany(static block => block.Parts).SelectMany(static part => part.Edges)) Open(graph, edge, 0);
        graph.Propagate();
        return graph;
    }

    private static void Open(ValueFlowGraph graph, ValueEdge edge, int gate)
    {
        if (gate == edge.Gates.Length) graph.Connect(edge.Source, edge.Target);
        else graph.When(edge.Gates[gate], () => Open(graph, edge, gate + 1));
    }

    private static CliTypeIdentity Enum(string name) => CliTypeIdentity.Named(Assembly, "Test", name, true, CliValueKind.I4);

    // The bodies' operands name their callees, fields and types.
    internal sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }

    internal sealed class Operands : ITypeOperandResolver
    {
        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) =>
            ((CilOperand.TypeIdentity)instruction.Operand).Value;
    }

    internal sealed class FieldReader : IValueFieldReader
    {
        public ValueField? Read(CilOperand operand) => operand is CilOperand.FieldInstance { Value: var field }
            ? new(new(ValueNodeKind.Field, field.Definition.Name), field.Definition, field.DeclaringType)
            : null;
    }

    // Kind is an enum of 32 bits, Small one of 8, Face an interface, and any other type is neither.
    internal sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => new(new(Assembly, 0x02000009), "Test", "Any", true, [], [])
        {
            IsEnum = identity == Kind || identity == Small,
            IsInterface = identity == Face,
            EnumUnderlyingType = identity == Kind ? Int : CliTypeIdentity.Primitive("u1", CliValueKind.I4, isValueType: true),
        };
    }

    // No type has a base type.
    internal sealed class Chains : IBaseTypeChainReader
    {
        public IEnumerable<EntityKey> Read(CliTypeIdentity type) => [Main.Definition.DeclaringType];
    }

    internal sealed class SiteKeys : IDispatchSiteKeyBuilder
    {
        public string Build(string caller, int offset) => $"{caller}@{offset}";
    }

    internal sealed class DelegateTypes : IDelegateTypeRecognizer
    {
        public bool Recognize(CliTypeIdentity type) => type == Callback;
    }

    internal sealed class Sites(string[] dispatched) : IMembership<string>
    {
        public bool Contains(string item) => dispatched.Contains(item);
    }

    internal sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }

    private sealed class NoTypes : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new InvalidOperationException("No operand names a type by key.");
    }
}
