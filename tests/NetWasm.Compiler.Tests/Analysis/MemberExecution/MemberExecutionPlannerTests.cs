// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests.Analysis.MemberExecution;

public sealed class MemberExecutionPlannerTests
{
    private readonly ExecutionPlannerFixture _f = new();
    private readonly List<string> _resolved = [];

    private sealed class Demands(Dictionary<EntityKey, RuntimeIntrinsic> intrinsics) : IMemberExecutionDemandClassifier
    {
        public RuntimeIntrinsic? Classify(MethodInstanceModel method) =>
            intrinsics.TryGetValue(method.Definition.Key, out var intrinsic) ? intrinsic : null;
    }

    private sealed class Callees(Func<MethodInstanceModel, MethodInstanceModel> callee) : IMemberCalleeResolver
    {
        public MethodInstanceModel Resolve(MethodInstanceModel member) => callee(member);
    }

    private sealed class Methods(Func<MethodInstanceModel, bool> supported) : IMemberMethodSupportChecker
    {
        public bool Check(MethodInstanceModel method) => supported(method);
    }

    private sealed class Fields(Func<FieldInstanceModel, bool> supported) : IMemberFieldSupportChecker
    {
        public bool Check(FieldInstanceModel field) => supported(field);
    }

    private sealed class Invokes(Func<MethodInstanceModel, bool> supported) : IDelegateInvokeSupportChecker
    {
        public bool Check(MethodInstanceModel method) => supported(method);
    }

    private sealed class Targets(ExecutionPlannerFixture f, List<string> resolved) : IMemberSupportTargetResolver
    {
        public MethodInstanceModel Resolve(string name, int parameterCount)
        {
            resolved.Add($"{name}/{parameterCount}");
            return f.Method(500 + resolved.Count, name, isStatic: true);
        }
    }

    private MemberExecutionPlan Plan(
        RuntimeIntrinsic[] demands,
        IEnumerable<MethodInstanceModel> descriptors,
        IEnumerable<FieldInstanceModel> fields,
        Func<MethodInstanceModel, bool>? methodSupport = null,
        Func<FieldInstanceModel, bool>? fieldSupport = null,
        Func<MethodInstanceModel, bool>? invokeSupport = null,
        Func<MethodInstanceModel, MethodInstanceModel>? callee = null)
    {
        var demanding = demands.Select((intrinsic, index) => (Method: _f.Method(900 + index, "Demand", isStatic: true), Intrinsic: intrinsic)).ToArray();
        var planner = new MemberExecutionPlanner(
            new Demands(demanding.ToDictionary(item => item.Method.Definition.Key, item => item.Intrinsic)),
            new Callees(callee ?? (member => member)),
            new Methods(methodSupport ?? (_ => true)), new Fields(fieldSupport ?? (_ => true)), new Invokes(invokeSupport ?? (_ => true)),
            new Targets(_f, _resolved));
        return planner.Plan([.. demanding.Select(item => item.Method), _f.Method(990, "Unrelated", isStatic: true)], descriptors, fields);
    }

    [Fact]
    public void WithNoDemandThePlanIsEmptyAndNothingIsResolved()
    {
        var plan = Plan([], [_f.Method(1, "Run")], [MemberExecutionFixtures.Field(isStatic: false)]);

        Assert.Same(MemberExecutionPlan.Empty, plan);
        Assert.Empty(_resolved);
    }

    [Fact]
    public void ExecutingMembersPlansTheSupportedMethodsByNameAndDedicatedSupport()
    {
        var second = _f.Method(2, "B");
        var first = _f.Method(1, "A");
        var skipped = _f.Method(3, "C");

        var plan = Plan([RuntimeIntrinsic.MemberExecuteMethod], [second, first, first, skipped], [],
            methodSupport: method => method != skipped);

        Assert.Equal([first.CanonicalName, second.CanonicalName], plan.Methods.Keys.Order(StringComparer.Ordinal));
        Assert.Same(first, plan.Methods[first.CanonicalName].Descriptor);
        Assert.Equal(["ThrowUnsupported/0"], _resolved);
        Assert.NotNull(plan.UnsupportedTarget);
        Assert.Single(plan.MethodInvokers);
        Assert.Empty(plan.Fields);
        Assert.Null(plan.DelegateInvocation);
    }

    [Fact]
    public void OnlyAVirtualMethodOfAReferenceTypeNeedsDispatch()
    {
        var direct = _f.Method(1, "Direct");
        var virtualMethod = _f.Method(2, "Virtual", isVirtual: true);
        var structMethod = _f.Method(3, "OnStruct", Type("Pair", valueType: true), isVirtual: true);

        var plan = Plan([RuntimeIntrinsic.MemberExecuteMethod], [direct, virtualMethod, structMethod], []);

        Assert.False(plan.Methods[direct.CanonicalName].RequiresDispatch);
        Assert.True(plan.Methods[virtualMethod.CanonicalName].RequiresDispatch);
        Assert.False(plan.Methods[structMethod.CanonicalName].RequiresDispatch);
        Assert.Empty(plan.Methods[direct.CanonicalName].Targets);
    }

    [Fact]
    public void AMemberIsPlannedByTheMethodThatRunsForIt()
    {
        var constructor = _f.Method(1, ".ctor");
        var creation = _f.Method(2, "Create", isVirtual: true);

        var plan = Plan([RuntimeIntrinsic.MemberExecuteMethod], [constructor], [],
            methodSupport: method => method == creation, callee: member => member == constructor ? creation : member);

        var planned = Assert.Single(plan.Methods);
        Assert.Equal(constructor.CanonicalName, planned.Key);
        Assert.Same(constructor, planned.Value.Descriptor);
        Assert.Same(creation, planned.Value.Callee);
        Assert.True(planned.Value.RequiresDispatch);
    }

    [Theory]
    [InlineData(RuntimeIntrinsic.MemberReadField)]
    [InlineData(RuntimeIntrinsic.MemberWriteField)]
    public void ReadingOrWritingFieldsPlansTheSupportedFieldsAndDedicatedSupport(RuntimeIntrinsic intrinsic)
    {
        var kept = MemberExecutionFixtures.Field(isStatic: false);
        var skipped = MemberExecutionFixtures.Field(isStatic: false, owner: Type("Other"));

        var plan = Plan([intrinsic], [], [kept, kept, skipped], fieldSupport: field => field == kept);

        Assert.Same(kept, Assert.Single(plan.Fields).Value);
        Assert.Equal(["ThrowUnsupported/0"], _resolved);
        Assert.Empty(plan.Methods);
        Assert.Empty(plan.MethodInvokers);
    }

    [Fact]
    public void ADynamicInvokePlansTheSupportedInvokesTheirInvokersAndFourSupportTargets()
    {
        var kept = _f.Method(1, "Invoke");
        var skipped = _f.Method(2, "Invoke");

        var plan = Plan([RuntimeIntrinsic.DelegateDynamicInvoke], [skipped, kept, kept], [], invokeSupport: method => method == kept);

        var invocation = Assert.IsType<DelegateDynamicInvokePlan>(plan.DelegateInvocation);
        Assert.Same(kept, Assert.Single(invocation.Methods).Value);
        Assert.Single(invocation.Invokers);
        Assert.Equal(
            ["ThrowDynamicInvokeUnsupported/0", "ThrowDynamicInvokeArgument/0", "ThrowDynamicInvokeParameterCount/0", "ThrowTargetInvocation/1"],
            _resolved);
        Assert.Equal("ThrowDynamicInvokeUnsupported", invocation.UnsupportedTarget.Definition.Name);
        Assert.Equal("ThrowDynamicInvokeArgument", invocation.ArgumentTarget.Definition.Name);
        Assert.Equal("ThrowDynamicInvokeParameterCount", invocation.ParameterCountTarget.Definition.Name);
        Assert.Equal("ThrowTargetInvocation", invocation.InvocationTarget.Definition.Name);
        Assert.Null(plan.UnsupportedTarget);
        Assert.Empty(plan.Methods);
        Assert.Empty(plan.Fields);
    }

    [Fact]
    public void EveryKindOfDemandPlansEveryKindOfMember()
    {
        var method = _f.Method(1, "Run");
        var invoke = _f.Method(2, "Invoke");

        var plan = Plan(
            [RuntimeIntrinsic.MemberExecuteMethod, RuntimeIntrinsic.MemberReadField, RuntimeIntrinsic.DelegateDynamicInvoke],
            [method, invoke], [MemberExecutionFixtures.Field(isStatic: false)]);

        Assert.Equal(2, plan.Methods.Count);
        Assert.Single(plan.Fields);
        Assert.Equal(2, plan.DelegateInvocation!.Methods.Count);
        Assert.Equal(5, _resolved.Count);
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndArguments()
    {
        var demands = new Demands([]);
        var callees = new Callees(member => member);
        var methods = new Methods(_ => true);
        var fields = new Fields(_ => true);
        var invokes = new Invokes(_ => true);
        var targets = new Targets(_f, _resolved);
        var planner = new MemberExecutionPlanner(demands, callees, methods, fields, invokes, targets);

        Assert.Throws<ArgumentNullException>(() => new MemberExecutionPlanner(null!, callees, methods, fields, invokes, targets));
        Assert.Throws<ArgumentNullException>(() => new MemberExecutionPlanner(demands, null!, methods, fields, invokes, targets));
        Assert.Throws<ArgumentNullException>(() => new MemberExecutionPlanner(demands, callees, null!, fields, invokes, targets));
        Assert.Throws<ArgumentNullException>(() => new MemberExecutionPlanner(demands, callees, methods, null!, invokes, targets));
        Assert.Throws<ArgumentNullException>(() => new MemberExecutionPlanner(demands, callees, methods, fields, null!, targets));
        Assert.Throws<ArgumentNullException>(() => new MemberExecutionPlanner(demands, callees, methods, fields, invokes, null!));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => planner.Plan([], null!, []));
        Assert.Throws<ArgumentNullException>(() => planner.Plan([], [], null!));
    }

    [Fact]
    public void TheFactoryComposesAPlannerThatPlansWhatTheFixtureSupports()
    {
        var demand = _f.Demand(1, RuntimeIntrinsic.MemberExecuteMethod);
        _f.RegisterType("System.Runtime.CompilerServices.RuntimeMemberExecution", _f.Method(2, "ThrowUnsupported", isStatic: true));
        var method = _f.Method(3, "Run");

        var plan = MemberExecutionPlannerFactory.Create(new MemberExecutionDemandClassifier(_f), _f, _f, _f, _f, _f, _f, _f)
            .Plan([demand], [method], []);

        Assert.Same(method, Assert.Single(plan.Methods).Value.Descriptor);
        Assert.NotNull(plan.UnsupportedTarget);
    }
}
