// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Analysis.LoopInvariantFields;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis;

internal sealed class MethodSpecializerFactory(
    IControlFlowGraphBuilderFactory graphBuilders,
    IControlFlowGraphAnalyzerFactory graphAnalyzers,
    ITypedStackValidatorFactory stackValidators) : IMethodSpecializerFactory
{
    private readonly IControlFlowGraphBuilderFactory _graphBuilders = graphBuilders ??
        throw new ArgumentNullException(nameof(graphBuilders));
    private readonly IControlFlowGraphAnalyzerFactory _graphAnalyzers = graphAnalyzers ??
        throw new ArgumentNullException(nameof(graphAnalyzers));
    private readonly ITypedStackValidatorFactory _stackValidators = stackValidators ??
        throw new ArgumentNullException(nameof(stackValidators));

    public IMethodSpecializer Create(
        ITypeDefinitionResolver typeDefinitions,
        ITypeRepository typeRepository,
        IMethodRepository methods,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        IFieldRepository fields,
        ITypeFinder types,
        ICalledMethodResolver calledMethods,
        IMethodImplementationResolver methodImplementations,
        ITypeRelationshipClassifier relationships,
        IMethodBodyReader methodBodies,
        WasmOptimizationSettings optimizationSettings,
        IRuntimeIntrinsicRegistry intrinsics,
        PlatformWorldCapabilities world,
        ITypeIdentityResolver typeIdentities,
        CompositeFormats.IToStringOnlyTypeClassifier toStringOnlyTypes,
        IClosedGenericConstraintClassifier constraints,
        IDispatchTargetResolver dispatchTargets,
        IDelegateMethodClassifier delegateMethods,
        INestedTypeResolver nestedTypes,
        IUnsafeAccessorFieldExposure accessorFields,
        bool unrollsLiteralComparisons)
    {
        var constrainedTargets = new ConstrainedCallTargetResolver(
            types,
            methods,
            methodImplementations);
        var stackEffects = new StackEffectResolver(calledMethods);
        var declaredRanges = new DeclaredValueRanges(methods, fields, typeDefinitions);
        var stackConsumers = new StackValueConsumerFinder(stackEffects);
        var calleeBodies = new CalleeMethodBodyReader(methodBodies);
        var effectFreeLoads = new EffectFreeLoadFinder(fields, typeRepository, new PreciseStaticConstructorClassifier(methods));
        var featureSwitches = new FeatureSwitchGetterValueSelector(world.FeatureSwitches,
            new FeatureSwitchStubValueSelector(world.FeatureSwitches));
        var switchDecided = new SwitchDecidedBranchPruner(calledMethods, featureSwitches);
        var defaultComparers = new DefaultComparerSelector(typeDefinitions, types, symbols, relationships);
        var knownArgumentUses = new KnownArguments.KnownArgumentUseFinder(calledMethods);
        var knownArgumentValues = new KnownArguments.KnownArgumentValueReader(calledMethods, delegateMethods, defaultComparers);
        var knownConstants = new KnownArguments.KnownConstantDomain(typeDefinitions);
        KnownArguments.KnownValueBodyAnalyzer KnownValueBodies() => new(_graphBuilders.Create(),
            _stackValidators.Create(typeRepository, fields, methods), new StackSlotOriginAnalyzer(calledMethods),
            new ReachingStores(StoredSlots.Arguments));
        var knownDelegateCalls = new KnownArguments.KnownDelegateCallResolver(delegateMethods,
            new Delegates.DelegateBindingPlanner(relationships, new ManagedMethodIdentityFactory()),
            new CompilerHandledCallClassifier(intrinsics), new NullableTypeResolver(), types, fields);
        IMethodRewriteRule[] beforeOrderTests =
        [
            // Before every other rule: a method ILLink.Substitutions.xml stubs has the stub's body instead of its own.
            new FeatureSwitchBodyStubRewriter(featureSwitches),
            // Then a field instruction naming a static field takes its static form, which every later rule expects.
            new StaticFieldInstanceAccessRewriter(fields),
            // Then, on the IL as C# wrote it, a monitor exit its caller's own entry provably precedes calls ExitHeld.
            new MonitorExitPairingRewriter(calledMethods, types, methods, methodInstances, symbols),
            // Then a synchronized method holds its monitor around its body, an entry the pairing above never sees.
            new SynchronizedMethodRewriter(types, methods, methodInstances, symbols),
            // A call to a method that only returns a string constant under the project's switches (an SR member) is
            // that constant, before the rules that read a constant format.
            new ConstantStringCallRewriter(calledMethods, calleeBodies, switchDecided, typeRepository,
                new PreciseStaticConstructorClassifier(methods)),
            // Then an ordinal comparison with a short literal, one an SR constant included, calls the unrolled one, on
            // the IL as C# wrote it, where the literal is next to the call.
            .. unrollsLiteralComparisons
                ? [
                    new OrdinalLiteralComparisonRewriter(calledMethods,
                        new OrdinalLiteralHelperResolver(types, methods, methodInstances, symbols, "System.String")),
                    // And one of a span of chars with a short literal's span.
                    new OrdinalLiteralSpanComparisonRewriter(calledMethods,
                        new OrdinalLiteralHelperResolver(types, methods, methodInstances, symbols, "System.MemoryExtensions")),
                ]
                : Array.Empty<IMethodRewriteRule>(),
            // A string.Format of a constant format calls its typed form with the arguments it boxed, before coercion
            // converts each one the call now passes as it was to its parameter's type.
            new CompositeFormats.ConstantCompositeFormatRewriter(
                new CompositeFormats.CompositeFormatCallResolver(calledMethods, calleeBodies, switchDecided),
                toStringOnlyTypes,
                new NullableTypeResolver(),
                types,
                methods,
                methodInstances,
                symbols,
                _graphBuilders.Create(),
                _stackValidators.Create(typeRepository, fields, methods),
                new StackSlotOriginAnalyzer(calledMethods),
                new StaticReferenceTypeAnalyzer(calledMethods, fields)),
            // An interpolated hole that formats a primitive integer as hexadecimal with a constant format, on a handler
            // without a custom formatter, writes its digits without Number's parser of item formats.
            new CompositeFormats.InterpolatedHexHoleRewriter(
                calledMethods,
                types,
                methods,
                methodInstances,
                symbols,
                _graphBuilders.Create(),
                _stackValidators.Create(typeRepository, fields, methods),
                new StackSlotOriginAnalyzer(calledMethods)),
            // First of the rest, so every later rule sees an argument or store of the kind declared.
            new ImplicitCoercionRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                new NarrowingCoercionFinder(methods, typeDefinitions, declaredRanges,
                    new IntegerRangeAnalysis(stackEffects, declaredRanges))),
            // Second, so every later rule meets each leave on an empty stack, exiting a block.
            new LeaveRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
            // A known-argument copy's fixed values, before the rules that fold what they decide.
            new KnownArguments.KnownArgumentBodyRewriter(KnownValueBodies(), knownArgumentValues, knownArgumentUses,
                dispatchTargets, knownDelegateCalls),
            new KnownArguments.KnownConstantArgumentRewriter(KnownValueBodies(), knownArgumentValues, knownConstants),
            .. optimizationSettings.SwitchBitTests == SwitchBitTestPolicy.Conservative
                ? [new SwitchBitTestRewriter()]
                : Array.Empty<IMethodRewriteRule>(),
            new SharedReturnEpilogueRewriter(),
            new Int32LocalInitializerRewriter(),
            new ValueTypeFieldReadRewriter(),
            new AggregateFieldHoistingRewriter(
                new AggregateFieldHoistingPlanner(
                    _graphBuilders,
                    _graphAnalyzers,
                    new FieldProjectionResolver(
                        calleeBodies,
                        calledMethods,
                        fields,
                        typeDefinitions),
                    optimizationSettings.LoopInvariantFieldHoisting)),
            new RectangularArrayCallRewriter(),
            new DelegateMethodRewriter(_graphBuilders.Create(), calledMethods, symbols),
            new ParameterlessNewExpressionRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols, types),
            new ResourceManagerTypeSourceRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols),
            new IntrinsicCallRewriter(calledMethods, symbols),
            new TypeEqualityOperatorRewriter(calledMethods, symbols),
            new DelegateInvokeMethodTokenRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols),
            new DelegateDynamicInvokeCallRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols,
                _graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                new StaticReferenceTypeAnalyzer(calledMethods, fields)),
            new ArrayCopyCallRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols,
                _graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                new StaticReferenceTypeAnalyzer(calledMethods, fields)),
            new ExecutingAssemblyCallRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols,
                typeIdentities),
            new PlatformWorldCallRewriter(calledMethods, symbols, world),
            new HardwareIntrinsicSupportCallRewriter(calledMethods, symbols, calleeBodies),
            new FeatureSwitchCallRewriter(_graphBuilders.Create(), calledMethods, effectFreeLoads, featureSwitches),
            new RuntimeConfigurationRewriter(symbols, world.RuntimeProperties),
            new PlatformServices.PlatformServiceBindingRewriter(calledMethods, symbols, world),
            new ClosedTypePropertyCallRewriter(calledMethods, symbols, typeDefinitions),
            new ClosedEnumUnderlyingTypeRewriter(calledMethods, symbols, typeDefinitions),
            new ClosedTypeAssignabilityRewriter(_graphBuilders.Create(), calledMethods, symbols, typeDefinitions,
                relationships, new ClosedTypeIdentityComparer(typeDefinitions)),
            new ClosedTypeContainsReferencesCallRewriter(calledMethods, symbols, typeDefinitions, fields),
            new InterlockedCallRewriter(calledMethods, symbols),
            new ActivatorCallRewriter(
                typeDefinitions,
                methods,
                methodInstances,
                symbols),
            new GenericInstanceCreationRewriter(_graphBuilders.Create(), calledMethods, symbols, typeDefinitions, methods,
                methodInstances, constraints),
            new StringConstructorRewriter(calledMethods, types, methods, methodInstances, symbols),
            new CreateSpanCallRewriter(
                calledMethods,
                new ReadOnlySpanDataResolver(typeDefinitions)),
            new RvaPointerSpanRewriter(
                calledMethods,
                fields,
                typeIdentities,
                typeDefinitions,
                methods),
            new InitializeArrayCallRewriter(
                calledMethods,
                symbols),
            new DefaultComparerCallRewriter(
                defaultComparers,
                methods,
                methodInstances,
                calledMethods,
                symbols,
                constrainedTargets,
                stackConsumers,
                calleeBodies,
                optimizationSettings.Devirtualization == DevirtualizationPolicy.ExactType),
            new EnumEqualsCallRewriter(typeDefinitions, calledMethods, symbols,
                optimizationSettings.AllocationElimination != AllocationEliminationPolicy.Disabled),
            new BoxedReceiverCallRewriter(
                methods,
                new NullableTypeResolver(),
                relationships,
                stackEffects),
            new ConstrainedCallRewriter(
                types,
                typeDefinitions,
                methods,
                methodInstances,
                symbols,
                constrainedTargets,
                intrinsics),
            new ClosedTypeComparisonRewriter(
                _graphBuilders.Create(),
                calledMethods,
                new PureReferenceComparisonClassifier(calleeBodies, calledMethods, typeDefinitions, methods, new SharedReturnEpilogueRewriter(), intrinsics),
                new ClosedTypeIdentityComparer(typeDefinitions)),
            new ExactObjectTypeRewriter(_graphBuilders.Create(), calledMethods, fields, typeDefinitions,
                new NullableTypeResolver()),
            new ConstantTypeMaterializationRewriter(_graphBuilders.Create()),
            new ReferenceTypeBoxRemover(typeDefinitions),
            new BoxedNullComparisonRewriter(_graphBuilders.Create(), new NullableTypeResolver()),
            new BoxedTypeTestRewriter(_graphBuilders.Create(), new NullableTypeResolver(), relationships),
            new NonReturningCallRewriter(calledMethods, calleeBodies, intrinsics),
            new KnownSizeRewriter(calledMethods, world.NativeIntegerSize),
            new KnownPlatformCheckRewriter(calledMethods),
            new BitCastCallRewriter(calledMethods, types, methods, methodInstances, symbols),
            new VectorElementReadRewriter(calledMethods, types, methods, methodInstances, symbols),
            new ConstantStaticFieldRewriter(fields, typeIdentities, typeDefinitions, methods, calleeBodies),
        ];
        return new MethodSpecializer(
        [
            .. beforeOrderTests,
            // A sort's test of its comparison, answered before folding takes the path the answer leaves. A comparison
            // is read as the rules above leave its body and its callees' (constrained calls direct, default comparers
            // devirtualized, boxed null tests decided); only compiles that analyze across methods read one.
            new DefaultOrder.DefaultOrderCallRewriter(calledMethods, symbols, KnownValueBodies(), knownArgumentValues,
                new DefaultOrder.ComparerCompareResolver(types, methods, dispatchTargets),
                optimizationSettings.KnownArgumentSpecialization == KnownArgumentSpecializationPolicy.Copies
                    ? new DefaultOrder.DefaultOrderClassifier(calleeBodies, calledMethods, intrinsics, typeDefinitions,
                        new MethodSpecializer(beforeOrderTests))
                    : new DefaultOrder.UnreadDefaultOrderClassifier()),
            ConstantBranchFoldingFactory.Create(_graphBuilders.Create()),
            // After folding, so a call a folded branch cut off makes no copy, and before selects, which join the values
            // a call could otherwise know.
            .. optimizationSettings.KnownArgumentSpecialization == KnownArgumentSpecializationPolicy.Copies
                ? [
                    // A copy's second look at its arguments: the fold above left each load after `p ??= X` reading one
                    // store's value, so the uses there take it, and the null tests they answer fold. Only a body this
                    // changes is folded again.
                    new ConstantCallFoldingRule(
                        new KnownArguments.KnownArgumentBodyRewriter(KnownValueBodies(), knownArgumentValues, knownArgumentUses,
                            dispatchTargets, knownDelegateCalls),
                        new MethodSpecializer([ConstantBranchFoldingFactory.Create(_graphBuilders.Create())])),
                    new ConstantCallFoldingRule(
                        new KnownArguments.KnownConstantArgumentRewriter(KnownValueBodies(), knownArgumentValues, knownConstants),
                        new MethodSpecializer([ConstantBranchFoldingFactory.Create(_graphBuilders.Create())])),
                    new KnownArguments.KnownArgumentCallSpecializer(KnownValueBodies(), calledMethods, knownArgumentValues,
                        new KnownArguments.KnownArgumentProfitClassifier(calleeBodies, KnownValueBodies(),
                            knownArgumentUses, dispatchTargets,
                            new KnownArguments.KnownArgumentCopyClassifier(new CompilerHandledCallClassifier(intrinsics)),
                            knownDelegateCalls, knownConstants),
                        new KnownArguments.CachedDelegateCreationView(
                            new KnownArguments.CachedDelegateFieldClassifier(fields, typeRepository, methods, nestedTypes,
                                accessorFields, calleeBodies, calledMethods),
                            calledMethods),
                        knownConstants),
                ]
                : Array.Empty<IMethodRewriteRule>(),
            // After folding, so a branch a constant decides is gone rather than turned into a select; a check that
            // ends an arm moves out of it, conditions chained with && and || merge first, so the arms they choose
            // between can be selected, and comparisons of the same operands read them once, so each can be computed
            // after its arms.
            .. optimizationSettings.ConditionalSelects == ConditionalSelectPolicy.Enabled
                ? [
                    new ThrowCheckHoister(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
                    new ConditionChainRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
                    new RepeatedConditionOperandReuser(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
                    new ConditionalSelectRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
                ]
                : Array.Empty<IMethodRewriteRule>(),
            // After the branches a folded check cut off are gone, with the last reads of the locals they used.
            new UnreadLocalStoreRewriter(_graphBuilders.Create(), effectFreeLoads),
        ]);
    }
}
