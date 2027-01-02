// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class MemberReachabilityExpanderTests
{
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Owner = Class("Owner");
    private static readonly CliTypeIdentity Structure =
        CliTypeIdentity.Named(Assembly, "Test", "Structure", isValueType: true);

    private readonly ExpansionSession _closure = new();
    private readonly Planner _planner = new();

    [Fact]
    public void AddsTheDescriptorsThePlanNames()
    {
        foreach (var name in new[] { "RuntimeMethodInfo", "RuntimeFieldInfo", "RuntimePropertyInfo" })
        {
            _closure.World.Define($"System.Reflection.{name}");
        }
        _closure.World.Define("System.Void");
        _closure.World.Define("System.Int32");
        _closure.World.Define("Test.Owner");
        _closure.World.Define("Test.Required");
        var method = Instance("Run", Owner, 0x06000101);
        var field = Field(Owner, Int32, isStatic: false);
        var property = new PropertyInstanceModel(
            new PropertyDefinitionModel(new EntityKey(Assembly, 0x17000001), new EntityKey(Assembly, 0x02000001), "Size", Int32, [], null, null),
            Owner, Int32, [], null, null);
        _planner.Descriptors = new MemberDescriptorPlan(
            ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(method.CanonicalName, method),
            ImmutableDictionary<string, FieldInstanceModel>.Empty.Add(field.CanonicalName, field),
            ImmutableDictionary<string, PropertyInstanceModel>.Empty.Add(property.CanonicalName, property),
            [Class("Required")], ["named"], ["Run"]);
        _closure.Ledger.RequiresMemberNames = true;

        Expand();
        Expand();

        Assert.Same(method, _closure.Ledger.MethodDescriptors[method.CanonicalName]);
        Assert.Same(field, _closure.Ledger.FieldDescriptors[field.CanonicalName]);
        Assert.Same(property, _closure.Ledger.PropertyDescriptors[property.CanonicalName]);
        Assert.Contains(Class("Required"), _closure.Ledger.RuntimeTypes);
        Assert.Contains("named", _closure.Ledger.NamedMemberDescriptors);
        Assert.Contains("Run", _closure.Ledger.Strings);
        Assert.All(_planner.Requests, request => Assert.True(request.IncludePropertyAssociations && request.IncludeNames));
        Assert.Empty(_planner.Requests[0].MethodDescriptors);
        Assert.Same(method, Assert.Single(_planner.Requests[1].MethodDescriptors).Value);
        Assert.Same(field, Assert.Single(_planner.Requests[1].FieldDescriptors).Value);
        // The execution plan reads the descriptors just added.
        Assert.Same(method, Assert.Single(_planner.PlannedMethods));
        Assert.Same(field, Assert.Single(_planner.PlannedFields));
    }

    [Fact]
    public void LeavesTheNamesOutUntilTheProgramReadsThem()
    {
        Expand();

        Assert.False(Assert.Single(_planner.Requests).IncludeNames);
    }

    [Fact]
    public void ReadsEachReachedMethodForItsDemandOnce()
    {
        var plain = Instance("Plain", Owner, 0x06000101);
        var invoke = Instance("Invoke", Owner, 0x06000102);
        var later = Instance("Later", Owner, 0x06000103);
        _planner.Asking.UnionWith([invoke, later]);
        _closure.Ledger.MethodInstanceOrder.AddRange([plain, invoke]);

        Expand();
        Assert.Equal([invoke], _planner.PlannedDemands);
        _closure.Ledger.MethodInstanceOrder.Add(later);
        Expand();

        Assert.Equal([invoke, later], _planner.PlannedDemands);
        Assert.Equal([plain, invoke, later], _planner.Classified);
    }

    [Fact]
    public void ReachesWhatADynamicInvocationCalls()
    {
        var targets = Enumerable.Range(0, 5).Select(index => Instance($"Target{index}", Owner, 0x06000110 + index)).ToArray();
        var invoked = Instance("Invoke", Owner, 0x06000120) with
        {
            Signature = new MethodSignatureModel(Structure, [CliTypeIdentity.ManagedByReference(Int32), Int64, Owner]),
        };
        _planner.Execution = MemberExecutionPlan.Empty with
        {
            UnsupportedTarget = targets[0],
            DelegateInvocation = new DelegateDynamicInvokePlan(
                ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(invoked.CanonicalName, invoked), [],
                targets[1], targets[2], targets[3], targets[4]),
        };

        Expand();

        Assert.Equal(targets, _closure.Ledger.Pending);
        Assert.All(targets, target => Assert.Contains(target.CanonicalName, _closure.Ledger.GeneratedCallees));
        // The values the invocation boxes: a by-reference parameter's element, and no reference.
        Assert.True(_closure.Ledger.AllocatedTypes.SetEquals([Int32, Int64, Structure]));
    }

    [Fact]
    public void ExecutesAConstructorOnAnObjectItAllocates()
    {
        var constructor = Instance(".ctor", Owner, 0x06000101) with { Signature = new MethodSignatureModel(Void, [Int32]) };
        _planner.Execution = Executing(constructor, dispatches: true);

        Expand();

        Assert.Equal([constructor], _closure.Ledger.Pending);
        Assert.True(_closure.Ledger.AllocatedTypes.SetEquals([Owner, Int32]));
        Assert.Empty(Assert.Single(_closure.Ledger.MemberExecution.Methods).Value.Targets);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CallsAMethodThatNeedsNoDispatch(bool isStatic)
    {
        var method = Instance("Run", Structure, 0x06000101) with { Signature = new MethodSignatureModel(Int64, [Int32]) };
        method = method with { Definition = method.Definition with { IsStatic = isStatic } };
        _planner.Execution = Executing(method, dispatches: false);

        Expand();

        Assert.Equal([method], _closure.Ledger.Pending);
        Assert.Contains(method.CanonicalName, _closure.Ledger.GeneratedCallees);
        Assert.Empty(_closure.Ledger.CallableMethods);
        // An instance method's receiver arrives boxed.
        Assert.True(_closure.Ledger.AllocatedTypes.SetEquals(isStatic ? [Int32, Int64] : [Int32, Int64, Structure]));
    }

    [Fact]
    public void GivesAMethodReplacedAtItsCallsAFunctionToCall()
    {
        var method = Instance("Run", Owner, 0x06000101);
        _planner.Replaced.Add(method);
        _planner.Execution = Executing(method, dispatches: false);

        Expand();

        Assert.Contains(method.CanonicalName, _closure.Ledger.GeneratedCallees);
        Assert.Same(method, Assert.Single(_closure.Ledger.CallableMethods).Value);
    }

    [Fact]
    public void ReachesTheMethodThatRunsForAMemberAndNotTheMember()
    {
        var constructor = Instance(".ctor", Owner, 0x06000101) with { Signature = new MethodSignatureModel(Void, [Int32]) };
        var creation = Instance("Create", Owner, 0x06000102) with { Signature = new MethodSignatureModel(Owner, [Int32]) };
        creation = creation with { Definition = creation.Definition with { IsStatic = true } };
        _planner.Execution = MemberExecutionPlan.Empty with
        {
            Methods = ImmutableDictionary<string, MemberMethodExecutionPlan>.Empty.Add(
                constructor.CanonicalName, new MemberMethodExecutionPlan(constructor, creation, false, [])),
        };

        Expand();

        Assert.Equal([creation], _closure.Ledger.Pending);
        Assert.True(_closure.Ledger.AllocatedTypes.SetEquals([Int32]));
    }

    [Fact]
    public void KeepsTheTargetsOfADispatchedMethod()
    {
        var declaration = Instance("Run", Owner, 0x06000101);
        _planner.Targets = [new DispatchTargetModel(Class("A"), Instance("Run", Class("A"), 0x06000102))];
        _planner.Execution = Executing(declaration, dispatches: true);

        Expand();

        Assert.Equal([declaration], _planner.Dispatched);
        Assert.Equal(_planner.Targets, _closure.Ledger.MemberExecution.Methods[declaration.CanonicalName].Targets);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReachesAnExecutedFieldAndItsValues(bool isStatic)
    {
        var (key, _) = _closure.World.Define("Test.Structure");
        var field = Field(Structure, Int64, isStatic) with { };
        field = field with { Definition = field.Definition with { DeclaringType = key } };
        _planner.Execution = MemberExecutionPlan.Empty with
        {
            Fields = ImmutableDictionary<string, FieldInstanceModel>.Empty.Add(field.CanonicalName, field),
        };

        Expand();

        Assert.Contains(field.Definition.Key, _closure.Ledger.Fields);
        Assert.True(_closure.Ledger.AllocatedTypes.SetEquals(isStatic ? [Int64] : [Int64, Structure]));
        Assert.Same(field, Assert.Single(_closure.Ledger.MemberExecution.Fields).Value);
    }

    [Fact]
    public void BoxesNoReceiverOfAClass()
    {
        var method = Instance("Run", Owner, 0x06000101);
        var field = Field(Owner, Owner, isStatic: false);
        _planner.Execution = Executing(method, dispatches: false) with
        {
            Fields = ImmutableDictionary<string, FieldInstanceModel>.Empty.Add(field.CanonicalName, field),
        };

        Expand();

        Assert.Empty(_closure.Ledger.AllocatedTypes);
    }

    // The closure reaches methods in the order they are added, and what a call admits can depend on which arrived
    // first, so two runs of the compiler must add a plan's members in the same order.
    [Fact]
    public void ReachesTheExecutedMethodsByName()
    {
        var methods = Enumerable.Range(0, 20).Select(index => Instance($"Run{index:D2}", Owner, 0x06000100 + index)).ToArray();
        _planner.Execution = MemberExecutionPlan.Empty with
        {
            Methods = methods.ToImmutableDictionary(static method => method.CanonicalName,
                static method => new MemberMethodExecutionPlan(method, method, false, []), StringComparer.Ordinal),
        };

        Expand();

        Assert.Equal(methods, _closure.Ledger.Pending);
    }

    [Fact]
    public void ReachesTheTypesTheDescriptorsRequireByName()
    {
        var types = Enumerable.Range(0, 20).Select(index => _closure.World.Define($"Test.Required{index:D2}").Identity).ToArray();
        _planner.Descriptors = _planner.Descriptors with { RequiredTypes = [.. types] };

        Expand();

        Assert.Equal(types, _closure.Ledger.TypeObjects);
    }

    [Fact]
    public void RequiresASession() => Assert.Throws<ArgumentNullException>(() => Expander().Expand(null!));

    private static CliTypeIdentity Class(string name) => CliTypeIdentity.Named(Assembly, "Test", name, isValueType: false);

    private static FieldInstanceModel Field(CliTypeIdentity owner, CliTypeIdentity type, bool isStatic) =>
        new(new FieldDefinitionModel(new EntityKey(Assembly, 0x04000001), new EntityKey(Assembly, 0x02000001), "value", type.StackKind, isStatic),
            owner, type);

    private static MemberExecutionPlan Executing(MethodInstanceModel method, bool dispatches) => MemberExecutionPlan.Empty with
    {
        Methods = ImmutableDictionary<string, MemberMethodExecutionPlan>.Empty.Add(
            method.CanonicalName, new MemberMethodExecutionPlan(method, method, dispatches, [])),
    };

    private void Expand() => Expander().Expand(_closure.Session);

    private MemberReachabilityExpander Expander() => new(_planner, _planner, _planner, _planner, _planner);

    private sealed class Planner : IMemberDescriptorPlanner, IMemberExecutionDemandClassifier, IMemberExecutionPlanner,
        IMemberDispatchTargetExpander, IDispatchTargetBodyClassifier
    {
        public MemberDescriptorPlan Descriptors { get; set; } = new(
            ImmutableDictionary<string, MethodInstanceModel>.Empty, ImmutableDictionary<string, FieldInstanceModel>.Empty,
            ImmutableDictionary<string, PropertyInstanceModel>.Empty, [], [], []);

        public MemberExecutionPlan Execution { get; set; } = MemberExecutionPlan.Empty;

        public HashSet<MethodInstanceModel> Asking { get; } = [];

        public ImmutableArray<DispatchTargetModel> Targets { get; set; } = [];

        public HashSet<MethodInstanceModel> Replaced { get; } = [];

        public List<MemberDescriptorPlanningRequest> Requests { get; } = [];

        public List<MethodInstanceModel> Classified { get; } = [];

        public List<MethodInstanceModel> Dispatched { get; } = [];

        public ImmutableArray<MethodInstanceModel> PlannedDemands { get; private set; } = [];

        public ImmutableArray<MethodInstanceModel> PlannedMethods { get; private set; } = [];

        public ImmutableArray<FieldInstanceModel> PlannedFields { get; private set; } = [];

        public MemberDescriptorPlan Build(MemberDescriptorPlanningRequest request)
        {
            Requests.Add(request);
            return Descriptors;
        }

        public RuntimeIntrinsic? Classify(MethodInstanceModel method)
        {
            Classified.Add(method);
            return Asking.Contains(method) ? default(RuntimeIntrinsic) : null;
        }

        public MemberExecutionPlan Plan(IEnumerable<MethodInstanceModel> reachableMethods,
            IEnumerable<MethodInstanceModel> methodDescriptors, IEnumerable<FieldInstanceModel> fieldDescriptors)
        {
            PlannedDemands = [.. reachableMethods];
            PlannedMethods = [.. methodDescriptors];
            PlannedFields = [.. fieldDescriptors];
            return Execution;
        }

        public bool RunsAsBody(MethodInstanceModel target) => !Replaced.Contains(target);

        public ImmutableArray<DispatchTargetModel> Expand(ReachabilitySession session, MethodInstanceModel member)
        {
            Dispatched.Add(member);
            return Targets;
        }
    }
}
