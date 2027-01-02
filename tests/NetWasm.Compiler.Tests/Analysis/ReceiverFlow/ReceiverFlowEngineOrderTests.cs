// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// What a node keeps past its caps depends on what reached it first, so the engine takes a view's methods in an order of
// its own: a view that lists them in another order gives the same flow. Each root method gives one value to Held.
public sealed class ReceiverFlowEngineOrderTests
{
    private static readonly AssemblyIdentity Assembly = new("Order");
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity Program = Named("Program");
    private static readonly CliTypeIdentity Action = Named("Action");
    private static readonly CliTypeIdentity Shared = Named("IShared");
    private static readonly FlowNodeKey Held = new(FlowNodeKind.Field, "Program.Held");

    // Nine values that a cast makes an IShared, and one of a type of its own: with the nine first, their bounds become
    // [IShared] before the last one comes, and with it among the first nine, what they all share is nothing.
    [Fact]
    public void BoundariesInAnyOrderLeaveTheSameBoundsPastTheCap()
    {
        MethodInstanceModel[] methods = [.. Enumerable.Range(1, ReceiverFlowGraph.MaximumBounds + 2)
            .Select(static index => Method(index, Named($"Item{index}")))];
        var flows = methods.ToDictionary(static method => method.CanonicalName, method => new FlowEdge(
            new FlowSource.Node(new(FlowNodeKind.Parameter, method.CanonicalName, 0), method == methods[^1] ? [] : [Shared]), Held, Object));

        string[] expected = [Shared.CanonicalName, Named($"Item{methods.Length}").CanonicalName];
        Assert.Equal(expected, Bounds(new View(methods) { Boundaries = methods }, flows));
        Assert.Equal(expected, Bounds(new View(methods) { Boundaries = [.. methods.Reverse()] }, flows));
    }

    // One object that is no delegate among more delegates than a node lists: come last, it isn't listed, and what stands
    // for it isn't only delegates whose targets the flow knows.
    [Fact]
    public void CallablesInAnyOrderLeaveTheSameObjectsPastTheCap()
    {
        MethodInstanceModel[] methods = [.. Enumerable.Range(1, ReceiverFlowGraph.MaximumObjects + 2).Select(static index => Method(index))];
        var flows = methods.ToDictionary(static method => method.CanonicalName, method => new FlowEdge(new FlowSource.Object(
            method == methods[0] ? new FlowObject.Exact(Program) : new FlowObject.Delegate(Action, method)), Held, Object));

        var listed = Value(new View(methods) { Callables = methods }, flows);
        var reversed = Value(new View(methods) { Callables = [.. methods.Reverse()] }, flows);

        Assert.Equal(new FlowObject.Exact(Program), listed.Objects[0]);
        Assert.True(Assert.Single(listed.Tops).Followed);
        Assert.Equal(listed.Objects, reversed.Objects);
        Assert.True(Assert.Single(reversed.Tops).Followed);
    }

    private static IEnumerable<string> Bounds(View view, Dictionary<string, FlowEdge> flows) =>
        Value(view, flows).Tops.Select(static bound => string.Join(" and ", bound.Types.Select(static type => type.CanonicalName)));

    private static FlowValue Value(View view, Dictionary<string, FlowEdge> flows)
    {
        var unrelated = new Unrelated();
        var engine = new ReceiverFlowEngine(
            new(new Summaries(flows), new AddressCallClassifier(), unrelated, unrelated, unrelated, unrelated, new TypeNumbering(), new RetypedReferences(), unrelated, unrelated,
                new ReceiverFlowArgumentTypeReader(new ArgumentTypeReader())),
            view, IgnoredReceiverFlowSummaries.Instance, NoReceiverFlowSummaryMemo.Instance);
        engine.ReachRoots();
        engine.Settle();
        return engine.Graph.Value(Held);
    }

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Test", name, false);

    private static MethodInstanceModel Method(int token, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(Void, [.. parameters]);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), $"M{token}", true, signature, 1), Program, [], signature);
    }

    private sealed class View(MethodInstanceModel[] methods) : IReceiverFlowProgramView
    {
        public IEntryLookup<string, ManagedMethodBody> MethodBodies { get; } =
            Lookups.Of(methods.ToDictionary(static method => method.CanonicalName, Body));

        public IEnumerable<ManagedMethodBody> Bodies => throw new InvalidOperationException("Every body is reached from a root.");

        public IMembership<string> DispatchSites { get; } = Lookups.Of(new HashSet<string>());

        public IEntryLookup<string, DispatchTargetList> DispatchTargets => throw new InvalidOperationException("No call is dispatched.");

        public IEntryLookup<object, IReadOnlyCollection<DispatchTargetModel>> CurrentTargets => throw new InvalidOperationException("No list grows.");

        public IEnumerable<MethodInstanceModel> Boundaries { get; init; } = [];

        public IEnumerable<MethodInstanceModel> Entries => [];

        public IEnumerable<MethodInstanceModel> Callables { get; init; } = [];

        public IEnumerable<CliTypeIdentity> MarshalledStructures => [];

        public ReceiverFlowGuards Guards => ReceiverFlowGuards.None;

        private static ManagedMethodBody Body(MethodInstanceModel method)
        {
            var body = new CilMethodBody(method.Definition, 0, [], [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())])
            {
                MethodInstance = method,
            };
            var entries = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty.Add(0, []);
            return new(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body), entries, entries));
        }
    }

    // Each method's body gives its one value to Held.
    private sealed class Summaries(Dictionary<string, FlowEdge> flows) : IReceiverFlowBatchSummarizerFactory, IReceiverFlowBatchSummarizer
    {
        public IReceiverFlowBatchSummarizer Create(IReceiverFlowSummaryMemo memo, IReceiverFlowSummaryObserver observer) => this;

        public IReadOnlyList<ReceiverFlowSummary> Summarize(IReadOnlyList<ReceiverFlowSummaryRequest> requests, Func<string, bool> isDispatchSite) =>
            [.. requests.Select(request => new ReceiverFlowSummary([flows[request.Body.Method.CanonicalName]], [], [], [], []))];
    }

    // No type is related to another, no method is an intrinsic, no field is asked for.
    private sealed class Unrelated : IDelegateTypeRecognizer, ITypeRelationshipClassifier, ITypeRelationshipKeyResolver, IRuntimeIntrinsicRegistry,
        IReceiverFlowFieldLayouts, IReceiverFlowBaseTypes
    {
        public bool Recognize(CliTypeIdentity type) => type == Action;

        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) => new(TypeRelationshipCharacteristics.None);

        public TypeRelationshipKeys Resolve(CliTypeIdentity type) => new(type.CanonicalName, FrozenSet<string>.Empty, Unbounded: true);

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }

        public ImmutableArray<(FlowNodeKey Node, CliTypeIdentity Type)> ReferenceFields(CliTypeIdentity type, bool statics = false) => [];

        public ImmutableArray<CliTypeIdentity> BaseTypes(CliTypeIdentity type) => [];
    }
}
