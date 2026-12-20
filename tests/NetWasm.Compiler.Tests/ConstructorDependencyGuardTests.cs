// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace NetWasm.Compiler.Tests;

// Every collaborator a compiler actor takes is required: its constructor rejects
// each missing one by name. A placeholder stands in for each other parameter, so
// each guard is reached in turn.
public sealed class ConstructorDependencyGuardTests
{
    // Actors live in the compiler and in the assemblies it composes.
    private static readonly string[] ActorAssemblies =
        ["NetWasm.Compiler", "NetWasm.Compiler.Wasm", "NetWasm.Compiler.Metadata", "NetWasm.Compiler.ControlFlow"];

    private static readonly string[] Actors =
    [
        "NetWasm.Compiler.Analysis.AddressTakenValues.ByReferenceAddressHolders",
        "NetWasm.Compiler.Analysis.AddressTakenValues.ByReferenceLocalForwarder",
        "NetWasm.Compiler.Analysis.AddressTakenValues.LaneStoringLocalAddressDereferenceFolder",
        "NetWasm.Compiler.Analysis.AddressTakenValues.LocalAddressDereferenceFolder",
        "NetWasm.Compiler.Analysis.AddressTakenValues.PlainStructSizes",
        "NetWasm.Compiler.Analysis.AddressTakenValues.StructLocalScalarReplacer",
        "NetWasm.Compiler.Analysis.AddressTakenValues.StructTemporaryFinder",
        "NetWasm.Compiler.Analysis.AddressTakenValues.StructTemporaryForwarder",
        "NetWasm.Compiler.Analysis.AddressTakenValues.StructViewLocalFinder",
        "NetWasm.Compiler.Analysis.AddressTakenValues.StructViewUseReader",
        "NetWasm.Compiler.Analysis.AddressTakenValues.StructViewLocalRetyper",
        "NetWasm.Compiler.Analysis.AddressTakenValues.TemporaryForwardingStructLocalScalarReplacer",
        "NetWasm.Compiler.Analysis.AddressTakenValues.VectorVariableAccessMatcher",
        "NetWasm.Compiler.Analysis.AddressTakenValues.ViewRetypingStructLocalScalarReplacer",
        "NetWasm.Compiler.Analysis.AddressTakenValues.WholeLocalBlockCopyFolder",
        "NetWasm.Compiler.Analysis.Allocations.NonEscapingAllocationReplacer",
        "NetWasm.Compiler.Analysis.Arrays.ArrayAccessOriginTracker",
        "NetWasm.Compiler.Analysis.Arrays.ArrayLoopNonZeroReadFinder",
        "NetWasm.Compiler.Analysis.Arrays.ArrayLoopNonZeroReadServices",
        "NetWasm.Compiler.Analysis.Arrays.CallReceiverRecorder",
        "NetWasm.Compiler.Analysis.Arrays.DominatedAccessProver",
        "NetWasm.Compiler.Analysis.Arrays.RectangularAccessRecorder",
        "NetWasm.Compiler.Analysis.Arrays.RepeatedArrayAccessEliminator",
        "NetWasm.Compiler.Analysis.Arrays.RepeatedArrayAccessPlanner",
        "NetWasm.Compiler.Analysis.Attributes.AttributeQueryCompileTimeAnswerer",
        "NetWasm.Compiler.Analysis.Attributes.RuntimeTypeAttributeQueryAcceptor",
        "NetWasm.Compiler.Analysis.Attributes.UnplannedAttributeQueryClosureBuilder",
        "NetWasm.Compiler.Analysis.Attributes.UnplannedAttributeQueryDescriber",
        "NetWasm.Compiler.Analysis.Attributes.ValidatedPropertyTableCilBuilder",
        "NetWasm.Compiler.Analysis.Attributes.ValidatedPropertyTableReducer",
        "NetWasm.Compiler.Analysis.Attributes.ValidatedTypePlanner",
        "NetWasm.Compiler.Analysis.BeforeFieldInitEntryInitializer",
        "NetWasm.Compiler.Analysis.ClosedEnumUnderlyingTypeRewriter",
        "NetWasm.Compiler.Analysis.ClosedGenericConstraintValidator",
        "NetWasm.Compiler.Analysis.ConditionalStoreMerger",
        "NetWasm.Compiler.Analysis.Constants.BaseTypeChainReader",
        "NetWasm.Compiler.Analysis.Constants.BuiltWithoutILBaseTypes",
        "NetWasm.Compiler.Analysis.Constants.ClassConstructorFieldStores",
        "NetWasm.Compiler.Analysis.Constants.ClassConstructorStep",
        "NetWasm.Compiler.Analysis.Constants.ConstantCallEvaluator",
        "NetWasm.Compiler.Analysis.Constants.ConstantTypeMaterializationRewriter",
        "NetWasm.Compiler.Analysis.Constants.ConstructorFieldWalk",
        "NetWasm.Compiler.Analysis.Constants.ConstructorObjectKeeping",
        "NetWasm.Compiler.Analysis.Constants.DeadJumpRewriter",
        "NetWasm.Compiler.Analysis.Constants.ExactObjectTypeRewriter",
        "NetWasm.Compiler.Analysis.Constants.InitializedFieldFinder",
        "NetWasm.Compiler.Analysis.Constants.InstanceConstructorFieldFlow",
        "NetWasm.Compiler.Analysis.Constants.InstanceConstructorFieldStores",
        "NetWasm.Compiler.Analysis.Constants.InstanceConstructorStep",
        "NetWasm.Compiler.Analysis.Constants.InstanceConstructorStepFactory",
        "NetWasm.Compiler.Analysis.Constants.KnownPlatformCheckRewriter",
        "NetWasm.Compiler.Analysis.Constants.KnownSizeRewriter",
        "NetWasm.Compiler.Analysis.Constants.MonitorOwnershipFactProgramReducer",
        "NetWasm.Compiler.Analysis.Constants.NeverNullFieldCandidateFinder",
        "NetWasm.Compiler.Analysis.Constants.NeverNullFieldFinder",
        "NetWasm.Compiler.Analysis.Constants.NeverNullFieldProgramReducer",
        "NetWasm.Compiler.Analysis.Constants.NonNullStoredFieldFinder",
        "NetWasm.Compiler.Analysis.Constants.ReducingReachabilityClosureBuilder",
        "NetWasm.Compiler.Analysis.Constants.ReferenceTypeBoxRemover",
        "NetWasm.Compiler.Analysis.Constants.SingleConstantCallEvaluator",
        "NetWasm.Compiler.Analysis.Constants.SingleConstantCallRewriter",
        "NetWasm.Compiler.Analysis.Constants.UnfoldedKnownConstantRewriter",
        "NetWasm.Compiler.Analysis.Constants.SoleAllocatedTypeProgramReducer",
        "NetWasm.Compiler.Analysis.Constants.UnimplementedVirtualCallProgramReducer",
        "NetWasm.Compiler.Analysis.Constants.UnmatchedTypeTestProgramReducer",
        "NetWasm.Compiler.Analysis.Constants.WrittenFieldRecordingClosureBuilder",
        "NetWasm.Compiler.Analysis.DefaultComparerCallRewriter",
        "NetWasm.Compiler.Analysis.DefaultComparerSelector",
        "NetWasm.Compiler.Analysis.DefaultOrder.ComparerCompareResolver",
        "NetWasm.Compiler.Analysis.DefaultOrder.DefaultOrderCallRewriter",
        "NetWasm.Compiler.Analysis.DefaultOrder.DefaultOrderClassifier",
        "NetWasm.Compiler.Analysis.DelegateMethodRewriter",
        "NetWasm.Compiler.Analysis.Devirtualization.ExactReceiverDevirtualizer",
        "NetWasm.Compiler.Analysis.DispatchSiteTargetSelector",
        "NetWasm.Compiler.Analysis.DynamicCasts.DynamicCastHelperResolver",
        "NetWasm.Compiler.Analysis.DynamicCasts.DynamicInterfaceCastableProgramReducer",
        "NetWasm.Compiler.Analysis.EffectFreeTypeInitializerClassifier",
        "NetWasm.Compiler.Analysis.EnumEqualsCallRewriter",
        "NetWasm.Compiler.Analysis.FieldContainers",
        "NetWasm.Compiler.Analysis.FieldLoadEffects",
        "NetWasm.Compiler.Analysis.FieldLoadEffectsFactory",
        "NetWasm.Compiler.Analysis.FieldLoadReuser",
        "NetWasm.Compiler.Analysis.FieldStoreOwnerFinder",
        "NetWasm.Compiler.Analysis.FinallyCloner",
        "NetWasm.Compiler.Analysis.Generations.YoungConstructorProverFactory",
        "NetWasm.Compiler.Analysis.InitializedStaticAccessProver",
        "NetWasm.Compiler.Analysis.IntegerCheckEliminator",
        "NetWasm.Compiler.Analysis.IntegerRangeAnalysis",
        "NetWasm.Compiler.Analysis.Loops.ArrayLoopIdiomRewriter",
        "NetWasm.Compiler.Analysis.Loops.ByRefLoopVersioner",
        "NetWasm.Compiler.Analysis.Loops.ByRefLoopVersioners",
        "NetWasm.Compiler.Analysis.Loops.ComparedValueRangesFactory",
        "NetWasm.Compiler.Analysis.Loops.CounterStepReader",
        "NetWasm.Compiler.Analysis.Loops.EffectFreeEntryPaths",
        "NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseBodyParser",
        "NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseLoopMatcher",
        "NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseLoopPrefixEmitter",
        "NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseWalkMatcher",
        "NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseWalkPrefixEmitter",
        "NetWasm.Compiler.Analysis.Loops.ElementwiseLoopVectorizer",
        "NetWasm.Compiler.Analysis.Loops.FiniteLoopProver",
        "NetWasm.Compiler.Analysis.Loops.HoistableReadSelector",
        "NetWasm.Compiler.Analysis.Loops.IdempotentLoopCollapser",
        "NetWasm.Compiler.Analysis.Loops.InitializedLoopFinder",
        "NetWasm.Compiler.Analysis.Loops.InvariantReadRunFinder",
        "NetWasm.Compiler.Analysis.Loops.LazyComparedValueRanges",
        "NetWasm.Compiler.Analysis.Loops.LoopEffectSummarizer",
        "NetWasm.Compiler.Analysis.Loops.LoopExitTestReader",
        "NetWasm.Compiler.Analysis.Loops.LoopInvariantCallHoister",
        "NetWasm.Compiler.Analysis.Loops.LoopInvariantExpressionHoister",
        "NetWasm.Compiler.Analysis.Loops.LoopInvariantHoisters",
        "NetWasm.Compiler.Analysis.Loops.LoopInvariantReadHoister",
        "NetWasm.Compiler.Analysis.Loops.LoopReadEffectSummarizer",
        "NetWasm.Compiler.Analysis.Loops.LoopStoreForwarder",
        "NetWasm.Compiler.Analysis.Loops.LoopTwinVersionFallback",
        "NetWasm.Compiler.Analysis.Loops.LoopWriteSummarizer",
        "NetWasm.Compiler.Analysis.Loops.ReductionLoopRewriter",
        "NetWasm.Compiler.Analysis.Loops.UnchangedTailArgumentFinder",
        "NetWasm.Compiler.Analysis.ManagedByRefEffectAnalyzerFactory",
        "NetWasm.Compiler.Analysis.NullChecks.ByRefNullCheckEliminator",
        "NetWasm.Compiler.Analysis.NullChecks.ObjectNullCheckPlanners",
        "NetWasm.Compiler.Analysis.NullChecks.ObjectReferenceAccesses",
        "NetWasm.Compiler.Analysis.NullChecks.UnprovenThisReceiverPlanner",
        "NetWasm.Compiler.Analysis.OperandPairReader",
        "NetWasm.Compiler.Analysis.PureCallReuser",
        "NetWasm.Compiler.Analysis.QuotientReuser",
        "NetWasm.Compiler.Analysis.Reachability.ReachabilityDerivedRootExpander",
        "NetWasm.Compiler.Analysis.Reachability.RuntimeReachabilityExpander",
        "NetWasm.Compiler.Analysis.ReachabilityClosureBuilder",
        "NetWasm.Compiler.Analysis.ReachableMethodAnalysisSession",
        "NetWasm.Compiler.Analysis.ReachableProgramBuilder",
        "NetWasm.Compiler.Analysis.ReachableProgramBuilderFactory",
        "NetWasm.Compiler.Analysis.ReachingStores",
        "NetWasm.Compiler.Analysis.ReceiverFlow.ClosureReceiverFlowFactory",
        "NetWasm.Compiler.Analysis.ReceiverFlow.FlowContributionRecordingClosureBuilder",
        "NetWasm.Compiler.Analysis.ReceiverFlow.MethodFlowContributionRecorder",
        "NetWasm.Compiler.Analysis.ReceiverFlow.OneMethodCallProgramReducer",
        "NetWasm.Compiler.Analysis.ReceiverFlow.ReachableProgramFlowView",
        "NetWasm.Compiler.Analysis.ReceiverFlow.ReceiverFlowAnalyzer",
        "NetWasm.Compiler.Analysis.ReceiverFlow.ReceiverFlowDispatchGate",
        "NetWasm.Compiler.Analysis.ReceiverFlow.ReceiverFlowEngine",
        "NetWasm.Compiler.Analysis.ReceiverFlow.ReceiverFlowGraph",
        "NetWasm.Compiler.Analysis.ReceiverFlow.ReceiverFlowReportingClosureBuilder",
        "NetWasm.Compiler.Analysis.ReceiverFlow.ReceiverFlowRestartingReducer",
        "NetWasm.Compiler.Analysis.ReceiverFlow.ReceiverFlowSummarizer",
        "NetWasm.Compiler.Analysis.ReceiverFlow.ReflectionObjectBounds",
        "NetWasm.Compiler.Analysis.ReceiverFlow.RuntimeWrittenFields",
        "NetWasm.Compiler.Analysis.RuntimeAsync.ContextChangeFactProgramReducer",
        "NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCallProgramReducer",
        "NetWasm.Compiler.Analysis.RvaSpanLocalEliminator",
        "NetWasm.Compiler.Analysis.StackDepthFitter",
        "NetWasm.Compiler.Analysis.StackValueConsumerFinder",
        "NetWasm.Compiler.Analysis.StaticAccessInitializerAgreementProgramBuilder",
        "NetWasm.Compiler.Analysis.StaticAccessInitializerClassifier",
        "NetWasm.Compiler.Analysis.StaticArrays.ValueConstructorPurityClassifier",
        "NetWasm.Compiler.Analysis.TypeInitializerResolver",
        "NetWasm.Compiler.ComponentModel.Raw.RawCoreRuntimeImportDeclarationBuilder",
        "NetWasm.Compiler.ControlFlow.Structuring.ContinuationExtentFinder",
        "NetWasm.Compiler.Diagnostics.CollectingCompilerMemoryReleaser",
        "NetWasm.Compiler.Diagnostics.LoggingAnalysisStepRecorder",
        "NetWasm.Compiler.Diagnostics.MemoryReleasingProgressReporter",
        "NetWasm.Compiler.EntryPoints.CompilationExportResolver",
        "NetWasm.Compiler.Interop.HostInteropManifestBuilder",
        "NetWasm.Compiler.Layout.StructMarshallingDataBuilder",
        "NetWasm.Compiler.Layout.StructMarshallingDataCollector",
        "NetWasm.Compiler.Layout.TypeObjectDataBuilder",
        "NetWasm.Compiler.Metadata.CachingBaseTypeIdentityResolver",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeImports.NativeImportAddressRedirector",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeImports.NativeImportForwarderBodyBuilder",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.RuntimeAsyncMemberResolver",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.RuntimeAsyncResumerBodyBuilder",
        "NetWasm.Compiler.Pipeline.MissingMemberRejectingMethodBodyReader",
        "NetWasm.Compiler.Pipeline.NativeVariadicCallPlannerFactory",
        "NetWasm.Compiler.Pipeline.ProgramReachabilityBuilder",
        "NetWasm.Compiler.Splitting.StubbingMethodBodyReader",
        "NetWasm.Compiler.Wasm.Emission.Instructions.Calls.ReceiverFlowAuditEmitter",
        "NetWasm.Compiler.Wasm.Emission.Methods.ExceptionFrameStrategySelector",
        "NetWasm.Compiler.Wasm.Emission.Methods.FieldByteRangeReader",
        "NetWasm.Compiler.Wasm.Emission.Methods.LandingPadRestoreEmitter",
        "NetWasm.Compiler.Wasm.Emission.Methods.ReturnBufferAddressUseClassifier",
        "NetWasm.Compiler.Wasm.Emission.Methods.ReturnBufferLocalFinder",
        "NetWasm.Compiler.Wasm.Emission.Methods.InstructionStackEffectResolver",
        "NetWasm.Compiler.Wasm.Emission.Methods.ReturnedLocalFillProver",
        "NetWasm.Compiler.Wasm.Emission.Methods.ReturnedLocalReader",
        "NetWasm.Compiler.Wasm.Emission.Methods.StructLaneFieldResolver",
        "NetWasm.Compiler.Wasm.Emission.Methods.StructLanePlanner",
        "NetWasm.Compiler.Wasm.Emission.StructResults.FieldArgumentConvention",
        "NetWasm.Compiler.Wasm.Emission.StructResults.FieldArgumentPlanner",
        "NetWasm.Compiler.Wasm.Emission.StructResults.FieldResultConvention",
        "NetWasm.Compiler.Wasm.Emission.StructResults.StructConventionCallClassifier",
        "NetWasm.Compiler.Wasm.Emission.StructResults.StructResultCallClassifier",
        "NetWasm.Compiler.Wasm.Emission.StructResults.StructResultClassifier",
        "NetWasm.Compiler.Wasm.Emission.StructResults.StructResultEmitter",
        "NetWasm.Compiler.Wasm.Emission.StructResults.StructResultScratchPlanner",
        "NetWasm.Compiler.Wasm.Emission.StructResults.ValueTypeArgumentConventionFactory",
        "NetWasm.Compiler.Wasm.Emission.StructResults.ValueTypeResultConventionFactory",
        "NetWasm.Compiler.Wasm.Emission.StructResults.ValueTypeReturnConventionFactory",
        "NetWasm.Compiler.Wasm.Outlining.SuspendPathRegionSelectorFactory",
    ];

    public static TheoryData<string, int> MissingDependencies()
    {
        var data = new TheoryData<string, int>();
        foreach (var name in Actors)
        {
            var constructor = Constructor(name);
            var parameters = constructor.GetParameters();
            for (var index = 0; index < parameters.Length; index++)
            {
                if (!parameters[index].ParameterType.IsValueType)
                    data.Add(name, index);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(MissingDependencies))]
    public void ConstructorsRejectEveryMissingDependency(string actor, int missing)
    {
        var constructor = Constructor(actor);
        var parameters = constructor.GetParameters();
        var arguments = parameters.Select(static parameter => Placeholder(parameter.ParameterType)).ToArray();
        arguments[missing] = null;

        var exception = Assert.Throws<TargetInvocationException>(() => constructor.Invoke(arguments));

        var guard = Assert.IsType<ArgumentNullException>(exception.InnerException);
        Assert.Equal(parameters[missing].Name, guard.ParamName);
    }

    // Actors that guard only some of their collaborators, by the parameters they guard.
    public static TheoryData<string, string> GuardedDependencies() => new()
    {
        { "NetWasm.Compiler.Analysis.WholeProgramAnalyzerFactory", "programFactRecorders" },
    };

    [Theory]
    [MemberData(nameof(GuardedDependencies))]
    public void ConstructorsRejectAMissingGuardedDependency(string actor, string missing)
    {
        var constructor = Constructor(actor);
        var parameters = constructor.GetParameters();
        var arguments = parameters.Select(static parameter => Placeholder(parameter.ParameterType)).ToArray();
        arguments[Array.FindIndex(parameters, parameter => parameter.Name == missing)] = null;

        var exception = Assert.Throws<TargetInvocationException>(() => constructor.Invoke(arguments));

        var guard = Assert.IsType<ArgumentNullException>(exception.InnerException);
        Assert.Equal(missing, guard.ParamName);
    }

    private static ConstructorInfo Constructor(string name)
    {
        var type = ActorAssemblies.Select(assembly => Assembly.Load(assembly).GetType(name))
            .Single(static candidate => candidate is not null)!;
        return Assert.Single(type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));
    }

    private static object? Placeholder(Type type) =>
        type.IsValueType ? Activator.CreateInstance(type)
        // A sequence or list of collaborators holds one (an array, not a proxy of IReadOnlyList<an internal planner>,
        // for the reason a logger below is not a proxy).
        : type.IsInterface && type.IsGenericType && type.GetGenericArguments() is [var element]
            && type.IsAssignableFrom(element.MakeArrayType()) ? Sequence(element)
        // A logger is a real null logger: DispatchProxy grants its proxy access to an interface's own assembly, not to a
        // type argument's, so ILogger<an internal actor> could only be proxied after another test had opened that
        // assembly to the proxies, which made this test depend on the order the suite runs in.
        : type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ILogger<>)
            ? typeof(NullLogger<>).MakeGenericType(type.GetGenericArguments()).GetField(nameof(NullLogger<object>.Instance))!
                .GetValue(null)
        // A delegate is one that returns its result type's default.
        : typeof(Delegate).IsAssignableFrom(type) ? Unused(type)
        // A public interface with a non-public member is its implementation, uninitialized (the constructor only stores
        // it): DispatchProxy opens an assembly to its proxies only for a non-public type, so overriding that member would
        // again depend on another proxy having opened the interface's assembly first.
        : type.IsInterface && type.IsVisible && type.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic).Length > 0
            ? RuntimeHelpers.GetUninitializedObject(Implementation(type))
        : type.IsInterface ? DispatchProxy.Create(type, typeof(UnusedDependencyProxy))
        : type == typeof(string) ? string.Empty
        : type.IsArray ? Array.CreateInstance(type.GetElementType()!, 0)
        : RuntimeHelpers.GetUninitializedObject(type);

    private static Type Implementation(Type contract) =>
        Assert.Single(contract.Assembly.GetTypes(), candidate =>
            candidate is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false } && contract.IsAssignableFrom(candidate));

    private static Delegate Unused(Type type)
    {
        var invoke = type.GetMethod("Invoke")!;
        var parameters = invoke.GetParameters().Select(static parameter => System.Linq.Expressions.Expression.Parameter(parameter.ParameterType)).ToArray();
        return System.Linq.Expressions.Expression.Lambda(type, System.Linq.Expressions.Expression.Default(invoke.ReturnType), parameters).Compile();
    }

    private static Array Sequence(Type element)
    {
        var sequence = Array.CreateInstance(element, 1);
        sequence.SetValue(Placeholder(element), 0);
        return sequence;
    }

#pragma warning disable CA1852 // DispatchProxy requires an inheritable proxy base type.
    private class UnusedDependencyProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException();
    }
#pragma warning restore CA1852
}
