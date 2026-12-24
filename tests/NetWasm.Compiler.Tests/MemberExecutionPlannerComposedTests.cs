// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests;

public sealed class MemberExecutionPlannerComposedTests
{
    // Only a method whose intrinsic executes a member, reads or writes a field, or invokes a delegate dynamically asks
    // for member execution; the closure gives the planner only those.
    [Theory]
    [InlineData(RuntimeIntrinsic.MemberExecuteMethod, true)]
    [InlineData(RuntimeIntrinsic.DelegateDynamicInvoke, true)]
    [InlineData(RuntimeIntrinsic.MemberReadField, true)]
    [InlineData(RuntimeIntrinsic.MemberWriteField, true)]
    [InlineData(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, false)]
    public void OnlyMemberIntrinsicsDemandExecution(RuntimeIntrinsic intrinsic, bool demands)
    {
        var f = new ExecutionPlannerFixture();
        var classifier = f.DemandClassifier();

        Assert.Equal(demands ? intrinsic : null, classifier.Classify(f.Demand(1, intrinsic)));
        Assert.Null(classifier.Classify(f.Method(2, "Plain", isStatic: true)));
    }

    [Fact]
    public void DynamicInvokePlansClosedDelegateDescriptorsAndDedicatedSupport()
    {
        var f = new ExecutionPlannerFixture();
        var demand = f.Demand(1, RuntimeIntrinsic.DelegateDynamicInvoke);
        var delegateType = Type("Callback");
        f.Delegates.Add(delegateType);
        var invoke = f.Method(
            2,
            "Invoke",
            delegateType,
            result: Type("Result", valueType: true),
            parameters: [Scalar, CliTypeIdentity.ManagedByReference(Type("Text"))]);
        var unsupported = f.Method(100, "ThrowDynamicInvokeUnsupported", isStatic: true);
        var argument = f.Method(101, "ThrowDynamicInvokeArgument", isStatic: true);
        var count = f.Method(102, "ThrowDynamicInvokeParameterCount", isStatic: true);
        var invocation = f.Method(
            103,
            "ThrowTargetInvocation",
            isStatic: true,
            parameters: [Type("Exception")]);
        f.RegisterType(
            "System.Runtime.CompilerServices.RuntimeMemberExecution",
            unsupported,
            argument,
            count,
            invocation);

        var plan = f.MemberPlanner().Plan([demand], [invoke, invoke], NeverEnumerate<FieldInstanceModel>());

        Assert.Empty(plan.Methods);
        Assert.Empty(plan.Fields);
        Assert.Null(plan.UnsupportedTarget);
        var dynamic = Assert.IsType<DelegateDynamicInvokePlan>(plan.DelegateInvocation);
        Assert.Same(invoke, Assert.Single(dynamic.Methods).Value);
        Assert.Equal(demand.Definition.Key, Assert.Single(dynamic.Invokers));
        Assert.Same(unsupported, dynamic.UnsupportedTarget);
        Assert.Same(argument, dynamic.ArgumentTarget);
        Assert.Same(count, dynamic.ParameterCountTarget);
        Assert.Same(invocation, dynamic.InvocationTarget);
        Assert.Equal(4, f.Resolutions.Count);
    }

    [Fact]
    public void DynamicInvokeExcludesOpenAndUnsupportedDelegateSignatures()
    {
        var f = new ExecutionPlannerFixture();
        var demand = f.Demand(1, RuntimeIntrinsic.DelegateDynamicInvoke);
        var delegateType = Type("Callback");
        var openDelegate = CliTypeIdentity.GenericInstantiation(
            Type("OpenCallback`1"),
            [CliTypeIdentity.GenericParameter(false, 0)]);
        f.Delegates.UnionWith([delegateType, openDelegate]);
        var nullable = CliTypeIdentity.GenericInstantiation(Type("Nullable`1", true), [Scalar]);
        f.NullableTypes.Add(nullable, Scalar);
        var nullableReference = CliTypeIdentity.GenericInstantiation(
            Type("NullableReference`1", true),
            [Type("Reference")]);
        f.NullableTypes.Add(nullableReference, Type("Reference"));
        var nullableValue = CliTypeIdentity.GenericInstantiation(
            Type("NullableValue`1", true),
            [Type("Value", valueType: true)]);
        f.NullableTypes.Add(nullableValue, Type("Value", valueType: true));
        var ordinary = f.Method(2, "Other", delegateType);
        var staticInvoke = f.Method(3, "Invoke", delegateType, isStatic: true);
        var openInvoke = f.Method(4, "Invoke", openDelegate);
        var nullableArgument = f.Method(5, "Invoke", delegateType, parameters: [nullable]);
        var unsupportedParameter = f.Method(
            6,
            "Invoke",
            delegateType,
            parameters: [CliTypeIdentity.FromStackKind(CliValueKind.Void)]);
        var nullableReferenceResult = f.Method(
            7,
            "Invoke",
            delegateType,
            result: nullableReference);
        var nullableValueResult = f.Method(
            8,
            "Invoke",
            delegateType,
            result: nullableValue);
        var malformedByReferenceParameter = f.Method(
            9,
            "Invoke",
            delegateType,
            parameters:
            [
                CliTypeIdentity.Primitive(
                    "byref-without-element",
                    CliValueKind.ManagedAddress),
            ]);
        RegisterDynamicSupport(f);

        var plan = f.MemberPlanner().Plan(
            [demand],
            [
                ordinary,
                staticInvoke,
                openInvoke,
                nullableArgument,
                unsupportedParameter,
                nullableReferenceResult,
                nullableValueResult,
                malformedByReferenceParameter,
            ],
            []);

        Assert.Empty(Assert.IsType<DelegateDynamicInvokePlan>(plan.DelegateInvocation).Methods);
    }

    [Fact]
    public void DynamicInvokeSupportsVoidAndRejectsOpenNullableResults()
    {
        var f = new ExecutionPlannerFixture();
        var demand = f.Demand(1, RuntimeIntrinsic.DelegateDynamicInvoke);
        var delegateType = Type("Callback");
        f.Delegates.Add(delegateType);
        var voidInvoke = f.Method(
            2,
            "Invoke",
            delegateType,
            result: CliTypeIdentity.FromStackKind(CliValueKind.Void));
        var openNullable = CliTypeIdentity.GenericInstantiation(
            Type("Nullable`1", valueType: true),
            [CliTypeIdentity.GenericParameter(method: false, index: 0)]);
        f.NullableTypes.Add(openNullable, Scalar);
        var openNullableInvoke = f.Method(
            3,
            "Invoke",
            delegateType,
            result: openNullable);
        var closedNullable = CliTypeIdentity.GenericInstantiation(
            Type("Nullable`1", valueType: true),
            [Scalar]);
        f.NullableTypes.Add(closedNullable, Scalar);
        var closedNullableInvoke = f.Method(
            4,
            "Invoke",
            delegateType,
            result: closedNullable);
        RegisterDynamicSupport(f);

        var plan = f.MemberPlanner().Plan(
            [demand],
            [voidInvoke, openNullableInvoke, closedNullableInvoke],
            []);

        var methods = Assert.IsType<DelegateDynamicInvokePlan>(
            plan.DelegateInvocation).Methods;
        Assert.Same(voidInvoke, methods[voidInvoke.CanonicalName]);
        Assert.Same(
            closedNullableInvoke,
            methods[closedNullableInvoke.CanonicalName]);
        Assert.Equal(2, methods.Count);
    }

    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.I8, true)]
    [InlineData(CliValueKind.F4, true)]
    [InlineData(CliValueKind.F8, true)]
    [InlineData(CliValueKind.ManagedReference, false)]
    [InlineData(CliValueKind.ValueType, false)]
    public void NullableScalarResultsAreSupportedWithoutEnablingNullableArguments(
        CliValueKind underlyingKind, bool supported)
    {
        var f = new ExecutionPlannerFixture();
        var underlying = CliTypeIdentity.FromStackKind(underlyingKind);
        var nullable = CliTypeIdentity.GenericInstantiation(Type("Nullable`1", true), [underlying]);
        f.NullableTypes.Add(nullable, underlying);
        var invoke = f.Demand(1, RuntimeIntrinsic.MemberExecuteMethod);
        var read = f.Demand(2, RuntimeIntrinsic.MemberReadField);
        var getter = f.Method(3, "Get", result: nullable);
        var acceptsNullable = f.Method(4, "Consume", parameters: [nullable]);
        var field = Field(1, nullable);
        f.UnsupportedSupport(member: true);

        var plan = f.MemberPlanner().Plan([invoke, read], [getter, acceptsNullable], [field]);

        Assert.Equal(supported, plan.Methods.ContainsKey(getter.CanonicalName));
        Assert.Equal(supported, plan.Fields.ContainsKey(field.CanonicalName));
        Assert.False(plan.Methods.ContainsKey(acceptsNullable.CanonicalName));
        Assert.Equal(invoke.Definition.Key, Assert.Single(plan.MethodInvokers));
    }

    [Fact]
    public void OpenNullableResultsRemainUnsupported()
    {
        var f = new ExecutionPlannerFixture();
        var nullable = CliTypeIdentity.GenericInstantiation(Type("Nullable`1", true),
            [CliTypeIdentity.GenericParameter(false, 0)]);
        f.NullableTypes.Add(nullable, Scalar);
        var invoke = f.Demand(1, RuntimeIntrinsic.MemberExecuteMethod);
        var getter = f.Method(2, "Get", result: nullable);
        f.UnsupportedSupport(member: true);

        var plan = f.MemberPlanner().Plan([invoke], [getter], []);

        Assert.Empty(plan.Methods);
    }

    [Fact]
    public void PlanRejectsNullDependenciesAndInputs()
    {
        var f = new ExecutionPlannerFixture();
        var d = f.DemandClassifier();
        Assert.Throws<ArgumentNullException>(() => new MemberExecutionDemandClassifier(null!));
        Assert.Throws<ArgumentNullException>(() => d.Classify(null!));
        Assert.Throws<ArgumentNullException>(() => MemberExecutionPlannerFactory.Create(null!, f, f, f, f, f, f, f, f));
        Assert.Throws<ArgumentNullException>(() => MemberExecutionPlannerFactory.Create(d, null!, f, f, f, f, f, f, f));
        Assert.Throws<ArgumentNullException>(() => MemberExecutionPlannerFactory.Create(d, f, null!, f, f, f, f, f, f));
        Assert.Throws<ArgumentNullException>(() => MemberExecutionPlannerFactory.Create(d, f, f, null!, f, f, f, f, f));
        Assert.Throws<ArgumentNullException>(() => MemberExecutionPlannerFactory.Create(d, f, f, f, null!, f, f, f, f));
        Assert.Throws<ArgumentNullException>(() => MemberExecutionPlannerFactory.Create(d, f, f, f, f, null!, f, f, f));
        Assert.Throws<ArgumentNullException>(() => MemberExecutionPlannerFactory.Create(d, f, f, f, f, f, null!, f, f));
        Assert.Throws<ArgumentNullException>(() => MemberExecutionPlannerFactory.Create(d, f, f, f, f, f, f, null!, f));
        Assert.Throws<ArgumentNullException>(() => MemberExecutionPlannerFactory.Create(d, f, f, f, f, f, f, f, null!));
        var planner = f.MemberPlanner();
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => planner.Plan([], null!, []));
        Assert.Throws<ArgumentNullException>(() => planner.Plan([], [], null!));
        Assert.Empty(f.Lookups);
        Assert.Empty(f.Resolutions);
    }

    [Fact]
    public void PlanWithoutMemberDemandDoesNotEnumerateDescriptorsOrResolveSupport()
    {
        var f = new ExecutionPlannerFixture();
        var unrelated = f.Demand(1, RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate);
        var ordinary = f.Method(2, "Ordinary");
        var planner = f.MemberPlanner();

        Assert.Same(MemberExecutionPlan.Empty, planner.Plan([], NeverEnumerate<MethodInstanceModel>(), NeverEnumerate<FieldInstanceModel>()));
        Assert.Same(MemberExecutionPlan.Empty, planner.Plan([unrelated, ordinary], NeverEnumerate<MethodInstanceModel>(), NeverEnumerate<FieldInstanceModel>()));
        Assert.Empty(f.Lookups);
        Assert.Empty(f.Resolutions);
        Assert.Empty(f.Recognitions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlanOnlyEnumeratesDemandedDescriptorKind(bool methodDemand)
    {
        var f = new ExecutionPlannerFixture();
        var demand = f.Demand(1, methodDemand ? RuntimeIntrinsic.MemberExecuteMethod : RuntimeIntrinsic.MemberReadField);
        var target = f.UnsupportedSupport(member: true);
        var method = f.Method(2, "Get");
        var field = Field(1, Scalar);

        var plan = f.MemberPlanner().Plan([demand],
            methodDemand ? [method] : NeverEnumerate<MethodInstanceModel>(),
            methodDemand ? NeverEnumerate<FieldInstanceModel>() : [field]);

        Assert.Equal(methodDemand ? 1 : 0, plan.Methods.Count);
        Assert.Equal(methodDemand ? 0 : 1, plan.Fields.Count);
        Assert.Same(target, plan.UnsupportedTarget);
        Assert.Equal(["System.Runtime.CompilerServices.RuntimeMemberExecution"], f.Lookups);
        Assert.Null(Assert.Single(f.Resolutions).Context);
    }

    [Theory]
    [InlineData(CliValueKind.ManagedReference)]
    [InlineData(CliValueKind.I4)]
    [InlineData(CliValueKind.I8)]
    [InlineData(CliValueKind.F4)]
    [InlineData(CliValueKind.F8)]
    public void PlanIncludesSupportedResultsAndPreservesDispatchRequirement(CliValueKind kind)
    {
        var f = new ExecutionPlannerFixture();
        var execute = f.Demand(1, RuntimeIntrinsic.MemberExecuteMethod);
        var read = f.Demand(2, RuntimeIntrinsic.MemberReadField);
        var result = CliTypeIdentity.FromStackKind(kind);
        var direct = f.Method(3, "Direct", result: result);
        var virtualMethod = f.Method(4, "Virtual", result: result, isVirtual: true);
        var abstractMethod = f.Method(5, "Abstract", result: result, isAbstract: true, isVirtual: true);
        var field = Field(1, result);
        var target = f.UnsupportedSupport(member: true);

        var plan = f.MemberPlanner().Plan([execute, read], [direct, virtualMethod, abstractMethod], [field]);

        Assert.Equal(3, plan.Methods.Count);
        Assert.Same(direct, plan.Methods[direct.CanonicalName].Descriptor);
        Assert.False(plan.Methods[direct.CanonicalName].RequiresDispatch);
        Assert.True(plan.Methods[virtualMethod.CanonicalName].RequiresDispatch);
        Assert.True(plan.Methods[abstractMethod.CanonicalName].RequiresDispatch);
        Assert.All(plan.Methods.Values, method => Assert.Empty(method.Targets));
        Assert.Same(field, Assert.Single(plan.Fields).Value);
        Assert.Same(target, plan.UnsupportedTarget);
    }

    [Theory]
    [InlineData(CliValueKind.ManagedReference)]
    [InlineData(CliValueKind.I4)]
    [InlineData(CliValueKind.I8)]
    [InlineData(CliValueKind.F4)]
    [InlineData(CliValueKind.F8)]
    public void PlanIncludesStaticMethodsAndSupportedParameters(CliValueKind kind)
    {
        var f = new ExecutionPlannerFixture();
        var execute = f.Demand(1, RuntimeIntrinsic.MemberExecuteMethod);
        var parameter = CliTypeIdentity.FromStackKind(kind);
        var method = f.Method(
            3,
            "Map",
            Type("StaticOwner", valueType: true),
            isStatic: true,
            parameters: [parameter]);
        f.UnsupportedSupport(member: true);

        var plan = f.MemberPlanner().Plan([execute], [method], []);

        Assert.Same(method, Assert.Single(plan.Methods).Value.Descriptor);
    }

    // Structs are values unless by-reference-like (see the stage 3 tests below).
    [Theory]
    [InlineData(CliValueKind.ManagedAddress)]
    [InlineData(CliValueKind.NativeInt)]
    [InlineData(CliValueKind.Unknown)]
    public void PlanExcludesUnsupportedResults(CliValueKind kind)
    {
        var f = new ExecutionPlannerFixture();
        var execute = f.Demand(1, RuntimeIntrinsic.MemberExecuteMethod);
        var read = f.Demand(2, RuntimeIntrinsic.MemberReadField);
        var result = CliTypeIdentity.FromStackKind(kind);
        var method = f.Method(3, "Get", result: result);
        var field = Field(1, result);
        var target = f.UnsupportedSupport(member: true);

        var plan = f.MemberPlanner().Plan([execute, read], [method], [field]);

        Assert.Empty(plan.Methods);
        Assert.Empty(plan.Fields);
        Assert.Same(target, plan.UnsupportedTarget);
    }

    [Fact]
    public void PlanExcludesUnsupportedOwnersSignaturesIntrinsicsAndDelegateInvokeDescriptors()
    {
        var f = new ExecutionPlannerFixture();
        var execute = f.Demand(1, RuntimeIntrinsic.MemberExecuteMethod);
        var read = f.Demand(2, RuntimeIntrinsic.MemberReadField);
        var delegateOwner = Type("Callback");
        f.Delegates.Add(delegateOwner);
        var refStruct = Type("RefStruct", valueType: true);
        f.Definitions[refStruct] = f.RegisterType("Fixture.RefStruct") with { IsByRefLike = true };
        var nullable = CliTypeIdentity.GenericInstantiation(Type("Nullable`1", true), [Scalar]);
        f.NullableTypes.Add(nullable, Scalar);
        var abstractNonVirtual = f.Method(4, "Abstract", isAbstract: true);
        var refStructMethod = f.Method(5, "Get", refStruct);
        var delegateInvoke = f.Method(6, "Invoke", delegateOwner);
        var unsupportedParameter = f.Method(
            7,
            "Get",
            parameters: [CliTypeIdentity.FromStackKind(CliValueKind.ManagedAddress)]);
        var intrinsic = f.Method(8, "Intrinsic");
        f.Intrinsics.Add(intrinsic.Definition.Key, RuntimeIntrinsic.StringLength);
        var refStructParameter = f.Method(9, "Take", parameters: [refStruct]);
        var nullableMethod = f.Method(10, "get_Value", nullable);
        var typeInitializer = f.Method(11, ".cctor", isStatic: true);
        var constant = Field(1, Scalar, isStatic: true);
        var literalField = constant with { Definition = constant.Definition with { IsLiteral = true } };
        var refStructField = Field(2, Scalar, refStruct);
        var nullableField = Field(3, Scalar, nullable);
        // An open owner, and constructors of an open type, of string and of an array, which the interpreter cannot run.
        var open = CliTypeIdentity.GenericInstantiation(Type("Box`1"), [CliTypeIdentity.GenericParameter(false, 0)]);
        var openMethod = f.Method(12, "Get", open);
        var voidResult = CliTypeIdentity.FromStackKind(CliValueKind.Void);
        var openConstructor = f.Method(13, ".ctor", open, voidResult);
        var stringConstructor = f.Method(14, ".ctor",
            CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false), voidResult,
            parameters: [Scalar]);
        var arrayConstructor = f.Method(15, ".ctor", CliTypeIdentity.Array(Scalar, 2), voidResult,
            parameters: [Scalar, Scalar]);
        var target = f.UnsupportedSupport(member: true);

        var plan = f.MemberPlanner().Plan([execute, read],
            [abstractNonVirtual, refStructMethod, delegateInvoke, unsupportedParameter, intrinsic, refStructParameter,
                nullableMethod, typeInitializer, openMethod, openConstructor, stringConstructor, arrayConstructor],
            [literalField, refStructField, nullableField]);

        Assert.Empty(plan.Methods);
        Assert.Empty(plan.Fields);
        Assert.Same(target, plan.UnsupportedTarget);
        Assert.Contains(delegateOwner, f.Recognitions);
    }

    // Stage 3 of the interpreter: struct receivers (no dispatch, the call runs on the box's contents), static
    // fields, fields of structs, void results, struct arguments and results, and constructors of concrete classes
    // and of structs.
    [Fact]
    public void PlanIncludesStructMembersStaticsVoidResultsAndConstructors()
    {
        var f = new ExecutionPlannerFixture();
        var execute = f.Demand(1, RuntimeIntrinsic.MemberExecuteMethod);
        var read = f.Demand(2, RuntimeIntrinsic.MemberReadField);
        var point = Type("Point", valueType: true);
        f.Definitions[point] = f.RegisterType("Fixture.Point");
        var concrete = Type("Concrete");
        f.Definitions[concrete] = f.RegisterType("Fixture.Concrete");
        var abstractClass = Type("AbstractBase");
        f.Definitions[abstractClass] = f.RegisterType("Fixture.AbstractBase") with { IsAbstract = true };
        var structMethod = f.Method(3, "ToString", point, Type("String"), isVirtual: true);
        var voidMethod = f.Method(4, "Reset", result: CliTypeIdentity.FromStackKind(CliValueKind.Void));
        var structValues = f.Method(5, "Offset", point, point, isStatic: true, parameters: [point, Scalar]);
        var classConstructor = f.Method(6, ".ctor", concrete, CliTypeIdentity.FromStackKind(CliValueKind.Void),
            parameters: [point]);
        var structConstructor = f.Method(7, ".ctor", point, CliTypeIdentity.FromStackKind(CliValueKind.Void),
            parameters: [Scalar, Scalar]);
        var abstractConstructor = f.Method(8, ".ctor", abstractClass, CliTypeIdentity.FromStackKind(CliValueKind.Void));
        var staticField = Field(1, Scalar, isStatic: true);
        var structField = Field(2, Scalar, point);
        var structValuedField = Field(3, point);
        f.UnsupportedSupport(member: true);

        var plan = f.MemberPlanner().Plan([execute, read],
            [structMethod, voidMethod, structValues, classConstructor, structConstructor, abstractConstructor],
            [staticField, structField, structValuedField]);

        Assert.Equal(5, plan.Methods.Count);
        Assert.False(plan.Methods[structMethod.CanonicalName].RequiresDispatch);
        Assert.Contains(voidMethod.CanonicalName, plan.Methods.Keys);
        Assert.Contains(structValues.CanonicalName, plan.Methods.Keys);
        Assert.False(plan.Methods[classConstructor.CanonicalName].RequiresDispatch);
        Assert.Contains(structConstructor.CanonicalName, plan.Methods.Keys);
        Assert.DoesNotContain(abstractConstructor.CanonicalName, plan.Methods.Keys);
        Assert.Equal(3, plan.Fields.Count);
    }

    // A dispatch target that is a runtime intrinsic (Enum.ToString on a boxed enum) has no body to call.
    [Fact]
    public void DispatchTargetsThatAreIntrinsicsDoNotRunAsBodies()
    {
        var f = new ExecutionPlannerFixture();
        var body = f.Method(3, "ToString");
        var intrinsic = f.Method(4, "ToString");
        f.Intrinsics.Add(intrinsic.Definition.Key, RuntimeIntrinsic.EnumToString);
        var classifier = new DispatchTargetBodyClassifier(f);

        Assert.True(classifier.RunsAsBody(body));
        Assert.False(classifier.RunsAsBody(intrinsic));
        Assert.Throws<ArgumentNullException>(() => classifier.RunsAsBody(null!));
        Assert.Throws<ArgumentNullException>(() => new DispatchTargetBodyClassifier(null!));
    }

    [Fact]
    public void PlanDeduplicatesDescriptorsAndIsIndependentOfEnumerationOrder()
    {
        var f = new ExecutionPlannerFixture();
        var execute = f.Demand(1, RuntimeIntrinsic.MemberExecuteMethod);
        var read = f.Demand(2, RuntimeIntrinsic.MemberReadField);
        var first = f.Method(3, "First");
        var second = f.Method(4, "Second");
        var firstField = Field(1, Scalar);
        var secondField = Field(2, Scalar);
        f.UnsupportedSupport(member: true);
        var planner = f.MemberPlanner();

        var reversed = planner.Plan([read, execute, read], [second, first, second], [secondField, firstField, secondField]);
        var ordered = planner.Plan([execute, read], [first, second], [firstField, secondField]);

        Assert.Equal(2, ordered.Methods.Count);
        Assert.Equal(2, ordered.Fields.Count);
        Assert.Equal(ordered.Methods.OrderBy(pair => pair.Key), reversed.Methods.OrderBy(pair => pair.Key));
        Assert.Equal(ordered.Fields.OrderBy(pair => pair.Key), reversed.Fields.OrderBy(pair => pair.Key));
        Assert.Same(StringComparer.Ordinal, ordered.Methods.KeyComparer);
        Assert.Same(StringComparer.Ordinal, ordered.Fields.KeyComparer);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void RejectsMissingOrAmbiguousSupportWithRuntimeContract(int count)
    {
        var f = new ExecutionPlannerFixture();
        var demand = f.Demand(1, RuntimeIntrinsic.MemberExecuteMethod);
        var candidates = Enumerable.Range(10, count).Select(row => f.Method(row, "ThrowUnsupported", isStatic: true)).ToArray();
        f.RegisterType("System.Runtime.CompilerServices.RuntimeMemberExecution", candidates);

        var exception = Assert.Throws<CompilerException>(() => f.MemberPlanner().Plan([demand], [], []));

        Assert.Equal(DiagnosticCode.RuntimeContract, exception.Diagnostic.Code);
        Assert.Empty(f.Resolutions);
    }

    [Fact]
    public void SupportSelectionRequiresStaticParameterlessNamedMethod()
    {
        var f = new ExecutionPlannerFixture();
        var demand = f.Demand(1, RuntimeIntrinsic.MemberReadField);
        var wrongName = f.Method(10, "Other", isStatic: true);
        var wrongStatic = f.Method(11, "ThrowUnsupported");
        var wrongParameters = f.Method(12, "ThrowUnsupported", isStatic: true, parameters: [Scalar]);
        var target = f.UnsupportedSupport(member: true);
        f.RegisterType("System.Runtime.CompilerServices.RuntimeMemberExecution", wrongName, wrongStatic, wrongParameters, target);

        Assert.Same(target, f.MemberPlanner().Plan([demand], [], []).UnsupportedTarget);
        Assert.Equal(target.Definition.Key, Assert.Single(f.Resolutions).Key);
    }

    private static FieldInstanceModel Field(int row, CliTypeIdentity type, CliTypeIdentity? owner = null, bool isStatic = false)
    {
        var definition = new FieldDefinitionModel(new(Assembly, 0x04000000 + row), new(Assembly, 0x02000001), $"Field{row}", type, isStatic);
        return new(definition, owner ?? Type("Owner"), type);
    }

    private static IEnumerable<T> NeverEnumerate<T>() =>
        Enumerable.Range(0, 1).Select<int, T>(_ =>
            throw new InvalidOperationException("Undemanded descriptors must not be enumerated."));

    private static void RegisterDynamicSupport(ExecutionPlannerFixture f)
    {
        var unsupported = f.Method(100, "ThrowDynamicInvokeUnsupported", isStatic: true);
        var argument = f.Method(101, "ThrowDynamicInvokeArgument", isStatic: true);
        var count = f.Method(102, "ThrowDynamicInvokeParameterCount", isStatic: true);
        var invocation = f.Method(
            103,
            "ThrowTargetInvocation",
            isStatic: true,
            parameters: [Type("Exception")]);
        f.RegisterType(
            "System.Runtime.CompilerServices.RuntimeMemberExecution",
            unsupported,
            argument,
            count,
            invocation);
    }
}
