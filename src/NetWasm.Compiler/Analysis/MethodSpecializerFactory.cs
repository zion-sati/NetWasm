// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Analysis.LoopInvariantFields;
using NetWasm.Compiler.Analysis.AddressLifetimes;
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
        CalleeFacts.CalleeReaders calleeReaders,
        WasmOptimizationSettings optimizationSettings,
        IRuntimeIntrinsicRegistry intrinsics,
        PlatformWorldCapabilities world,
        ITypeIdentityResolver typeIdentities,
        CompositeFormats.IToStringOnlyTypeClassifier toStringOnlyTypes,
        IClosedGenericConstraintClassifier constraints,
        IDispatchTargetResolver dispatchTargets,
        InterfaceMembers.IStaticInterfaceMethodResolver staticInterfaceMethods,
        IDelegateMethodClassifier delegateMethods,
        INestedTypeResolver nestedTypes,
        IUnsafeAccessorFieldExposure accessorFields,
        TypeFacts.ITypeTestDecider typeTests,
        ISoleRuntimeTypeClassifier unextendedClasses,
        TypeNames.IClosedTypeNameReader typeNames,
        bool unrollsLiteralComparisons)
    {
        // The string rewrites call helpers only NetWasm's own core library has.
        var hasStringHelpers = !world.Barebones;
        var constrainedTargets = ConstrainedCallTargetResolverFactory.Create(types, methods, methodImplementations);
        var stackEffects = new StackEffectResolver(calledMethods);
        var slotTypes = new SlotDeclaredTypeReader(new ArgumentTypeReader());
        var declaredRanges = new DeclaredValueRanges(methods, fields, typeDefinitions, slotTypes);
        var stackConsumers = new StackValueConsumerFinder(new StackValueTakerFinder(stackEffects));
        var calleeBodies = new CalleeMethodBodyReader(methodBodies);
        var firstArgumentReads = new FirstArgumentReadDetector(calleeBodies);
        var effectFreeLoads = new EffectFreeLoadFinder(fields, typeRepository, new PreciseStaticConstructorClassifier(methods));
        var featureSwitches = new FeatureSwitchGetterValueSelector(world.FeatureSwitches,
            new FeatureSwitchStubValueSelector(world.FeatureSwitches));
        var nullableTypes = new NullableTypeResolver();
        var boxPresences = new BoxPresenceReader(nullableTypes, typeDefinitions, fields);
        var treeMethods = new ExpressionTrees.TreeMethodReader(calledMethods, symbols);
        var delegateInvokes = new Delegates.DelegateInvokeResolver(typeDefinitions, methods, methodInstances, symbols);
        var booleanOperators = new ExpressionTrees.BooleanOperatorResolver(typeDefinitions, methods, methodInstances, symbols);
        var typedTreeMethods = new ExpressionTrees.TypedTreeMethodResolver(types, methods, methodInstances, symbols);
        var defaultComparers = new DefaultComparerSelector(typeDefinitions, types, symbols, relationships, nullableTypes);
        var knownArgumentUses = new KnownArguments.ComparedTypeUseFinder(
            new KnownArguments.KnownArgumentUseFinder(calledMethods, new BranchOperandCounter(), new LoweredSwitchTestReader(),
                new TypeFacts.TypeTestReader()),
            new KnownArguments.ComparedTypeReader(calledMethods, symbols));
        var knownArgumentValues = new KnownArguments.KnownArgumentValueReader(calledMethods, delegateMethods, defaultComparers);
        var knownConstants = new KnownArguments.KnownConstantDomain(typeDefinitions);
        var knownArgumentCopies = new KnownArguments.KnownArgumentCopyClassifier(new CompilerHandledCallClassifier(intrinsics));
        // Which instructions only compute a number, for the rewriters that turn branches into selects.
        var argumentKinds = new ArgumentKindReader();
        var pureValues = new PureValueReader(new PureInstructionEffectReader(argumentKinds), new Constants.IntegerConstantReader());
        KnownArguments.KnownValueBodyAnalyzer KnownValueBodies() => new(_graphBuilders.Create(),
            _stackValidators.Create(typeRepository, fields, methods), new StackSlotOriginAnalyzer(new PushedValueCounter(calledMethods)),
            new ReachingStores(StoredSlots.Arguments), StoredSlots.Arguments);
        var knownDelegateCalls = new KnownArguments.KnownDelegateCallResolver(delegateMethods,
            new Delegates.DelegateBindingPlanner(relationships, new ManagedMethodIdentityFactory()),
            new CompilerHandledCallClassifier(intrinsics), nullableTypes, firstArgumentReads, types, fields);
        var calleeArgumentUses = new KnownArguments.CalleeArgumentUseReader(calleeBodies, KnownValueBodies(), knownArgumentUses);
        KnownArguments.ArgumentTypeTestFinder ArgumentTypeTests(params KnownArguments.KnownArgumentUseKind[] kinds) =>
            new(calleeArgumentUses, knownArgumentCopies, kinds);
        KnownArguments.CachedDelegateCreationView CachedDelegates()
        {
            var entries = new NonFallthroughEntryFinder();
            var windows = new KnownArguments.CachedDelegateWindowFinder();
            var cachedFields = new KnownArguments.CachedDelegateFieldClassifier(new KnownArguments.CachedDelegateNestReader(
                fields, typeRepository, methods, nestedTypes, accessorFields, calleeBodies, calledMethods, entries, windows));
            return new(windows, cachedFields, new KnownArguments.ClosureDelegateCacheFinder(fields, cachedFields, calledMethods, entries), calledMethods, entries);
        }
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
            // An access of a field hot reload added calls what keeps the field beside the object, before a rule reads it as a field.
            new AddedFields.AddedFieldAccessRewriter(fields,
                new AddedFields.AddedFieldAccessorResolver(types, methods, methodInstances, symbols),
                new Allocations.ObjectReplacement.ReplacedInstructionSplicer()),
            // A call to a method that only returns a string constant under the project's switches (an SR member) is
            // that constant, before the rules that read a constant format.
            new ConstantStringCallRewriter(calledMethods, calleeReaders.ConstantStrings),
            // Then an ordinal comparison with a short literal, one an SR constant included, calls the unrolled one, on
            // the IL as C# wrote it, where the literal is next to the call.
            .. unrollsLiteralComparisons && hasStringHelpers
                ? [
                    new OrdinalLiteralComparisonRewriter(new OrdinalLiteralCallFormReader(calledMethods), new OrdinalLiteralSiteFinder(),
                        new OrdinalLiteralHelperResolver(types, methods, methodInstances, symbols, "System.String"), new NonFallthroughEntryFinder()),
                    // And one of a span of chars with a short literal's span.
                    new OrdinalLiteralSpanComparisonRewriter(calledMethods,
                        new OrdinalLiteralHelperResolver(types, methods, methodInstances, symbols, "System.MemoryExtensions"), new NonFallthroughEntryFinder()),
                ]
                : Array.Empty<IMethodRewriteRule>(),
            // A string.Format of a constant format calls its typed form with the arguments it boxed, before coercion
            // converts each one the call now passes as it was to its parameter's type.
            .. hasStringHelpers
                ? [
                    CompositeFormats.ConstantCompositeFormatRewriterFactory.Create(
                        calleeReaders.Formats,
                        toStringOnlyTypes,
                        new NullableTypeResolver(),
                        types,
                        methods,
                        methodInstances,
                        symbols,
                        _graphBuilders.Create(),
                        _stackValidators.Create(typeRepository, fields, methods),
                        new StackSlotOriginAnalyzer(new PushedValueCounter(calledMethods)),
                        new StaticReferenceTypeAnalyzer(calledMethods, fields, slotTypes, new PushedValueCounter(calledMethods))),
                    // An interpolated hole that formats a primitive integer as hexadecimal with a constant format, on a handler
                    // without a custom formatter, writes its digits without Number's parser of item formats.
                    CompositeFormats.InterpolatedHexHoleRewriterFactory.Create(
                        calledMethods,
                        types,
                        methods,
                        methodInstances,
                        symbols,
                        _graphBuilders.Create(),
                        _stackValidators.Create(typeRepository, fields, methods)),
                ]
                : Array.Empty<IMethodRewriteRule>(),
            // First of the rest, so every later rule sees an argument or store of the kind declared.
            new ImplicitCoercionRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                new NarrowingCoercionFinder(new StoredValueReader(methods, slotTypes), typeDefinitions,
                    new ValueFitProver(declaredRanges), IntegerRangeAnalysisFactory.Create(stackEffects, declaredRanges))),
            // Second, so every later rule meets each leave on an empty stack, exiting a block.
            new LeaveRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
            // A known-argument copy's fixed values, before the rules that fold what they decide.
            new KnownArguments.KnownArgumentBodyRewriter(KnownValueBodies(), knownArgumentValues, knownArgumentUses,
                dispatchTargets, knownDelegateCalls, typeTests),
            new KnownArguments.KnownConstantArgumentRewriter(KnownValueBodies(), knownArgumentValues, knownConstants),
            .. optimizationSettings.SwitchBitTests == SwitchBitTestPolicy.Conservative
                ? [new SwitchBitTestRewriter(new BranchEntryCounter(), new SwitchChainSideEntryDetector(), new SwitchChainReplacementPlanner())]
                : Array.Empty<IMethodRewriteRule>(),
            new SharedReturnEpilogueRewriter(),
            new Int32LocalInitializerRewriter(new NonFallthroughEntryFinder()),
            new ValueTypeFieldReadRewriter(new NonFallthroughEntryFinder(), new ValueTypeAddressLoadSelector()),
            new AggregateFieldHoistingRewriter(
                AggregateFieldHoistingPlannerFactory.Create(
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
            new ExpressionTrees.ConditionalLogicCallRewriter(calledMethods, treeMethods, booleanOperators, typedTreeMethods, symbols),
            new ExpressionTrees.BooleanOperatorTokenRewriter(calledMethods, booleanOperators, symbols),
            new ExpressionTrees.RectangularArrayBoundsCallRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                new StackSlotOriginAnalyzer(new PushedValueCounter(calledMethods)), calledMethods, typedTreeMethods, symbols),
            new ExpressionTrees.RectangularArrayCreationRewriter(calledMethods, symbols),
            new ExpressionTrees.DelegateInvokeTokenRewriter(treeMethods, delegateMethods, typedTreeMethods, new ExpressionTrees.TreeMethodTokenWriter()),
            new ExpressionTrees.MethodGroupTokenRewriter(treeMethods, delegateInvokes, typedTreeMethods, new ExpressionTrees.TreeMethodTokenWriter(), symbols),
            new ExpressionTrees.DelegateInvocationCallRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                new StackSlotOriginAnalyzer(new PushedValueCounter(calledMethods)), new TypeFacts.SoleStoreFinder(), calledMethods,
                new ExpressionTrees.TreeNodeTypeReader(calledMethods, treeMethods, delegateInvokes, symbols), delegateInvokes, typedTreeMethods, symbols),
            new ExpressionTrees.DelegateInvocationBodyRewriter(calledMethods, delegateInvokes,
                new MemberExecution.SupportedParameterChecker(new MemberExecution.SupportedStructChecker(nullableTypes, typeDefinitions), nullableTypes),
                typedTreeMethods, symbols),
            new ResourceManagerTypeSourceRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols,
                new Symbols.RuntimeTypeNameReader()),
            new IntrinsicCallRewriter(calledMethods, symbols, nullableTypes, new ConstrainedCallBoxer()),
            new TypeEqualityOperatorRewriter(calledMethods, symbols),
            new DelegateInvokeMethodTokenRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols, delegateInvokes),
            new DelegateDynamicInvokeCallRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols,
                _graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                new StaticReferenceTypeAnalyzer(calledMethods, fields, slotTypes, new PushedValueCounter(calledMethods)), delegateInvokes),
            new ArrayCopyCallRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols,
                _graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                new StaticReferenceTypeAnalyzer(calledMethods, fields, slotTypes, new PushedValueCounter(calledMethods))),
            new ExecutingAssemblyCallRewriter(calledMethods, typeDefinitions, methods, methodInstances, symbols,
                typeIdentities),
            new PlatformWorldCallRewriter(calledMethods, symbols, world),
            new HardwareIntrinsicSupportCallRewriter(calledMethods, symbols, calleeReaders.VectorAnswers),
            new RelaxedSimdSupportCallRewriter(calledMethods, symbols, optimizationSettings.RelaxedSimd),
            new FeatureSwitchCallRewriter(_graphBuilders.Create(), calledMethods, effectFreeLoads, featureSwitches),
            new RuntimeConfigurationRewriter(symbols, world.RuntimeProperties),
            new PlatformServices.PlatformServiceBindingRewriter(calledMethods, symbols, world),
            new ClosedTypePropertyCallRewriter(
                new TypePropertyCallReader(calledMethods, symbols),
                new ClosedTypePropertyAnswerer(typeDefinitions),
                new NonFallthroughEntryFinder()),
            new ClosedEnumUnderlyingTypeRewriter(calledMethods, symbols, typeDefinitions, new BranchTargetFinder()),
            new ClosedTypeAssignabilityRewriter(_graphBuilders.Create(), calledMethods, symbols, typeDefinitions,
                relationships, new ClosedTypeIdentityComparer(typeDefinitions), nullableTypes),
            new ClosedTypeContainsReferencesCallRewriter(calledMethods, typeDefinitions, fields),
            new ClosedVectorSupportCallRewriter(calledMethods),
            new InterlockedCallRewriter(calledMethods, symbols, typeDefinitions),
            new ActivatorCallRewriter(
                typeDefinitions,
                methods,
                methodInstances,
                symbols),
            new GenericInstanceCreationRewriter(
                _graphBuilders.Create(),
                new GenericCreationCallClassifier(calledMethods, symbols),
                new GenericCreationArgumentReader(),
                new GenericInstanceConstructorResolver(symbols, typeDefinitions, methods, methodInstances, constraints)),
            new StringConstructorRewriter(
                calledMethods, new StringCreationMethodResolver(types, methods, methodInstances, symbols), symbols),
            new CreateSpanCallRewriter(
                calledMethods,
                new ReadOnlySpanDataResolver(new CreateSpanTargetReader(), typeDefinitions),
                new NonFallthroughEntryFinder()),
            new RvaPointerSpanRewriter(
                calledMethods,
                fields,
                typeIdentities,
                typeDefinitions,
                methods,
                new NonFallthroughEntryFinder()),
            new InitializeArrayCallRewriter(calledMethods),
            new DefaultComparerCallRewriter(
                defaultComparers,
                methods,
                methodInstances,
                calledMethods,
                symbols,
                constrainedTargets,
                stackConsumers,
                firstArgumentReads,
                new NonFallthroughEntryFinder(),
                optimizationSettings.DefaultComparerCalls == DefaultComparerCallPolicy.AlwaysDirect ||
                    optimizationSettings.Devirtualization == DevirtualizationPolicy.ExactType),
            new EnumEqualsCallRewriter(typeDefinitions, calledMethods, symbols, new NonFallthroughEntryFinder(),
                optimizationSettings.AllocationElimination != AllocationEliminationPolicy.Disabled),
            new BoxedReceiverCallRewriter(
                new BoxedReceiverSiteFinder(calledMethods, new ReceiverReferenceClassifier(new AddressCarrierClassifier(typeDefinitions)),
                    new NullableTypeResolver(), relationships, stackEffects,
                    new NonFallthroughEntryFinder()),
                new BoxedReceiverSplicer()),
            ConstrainedCallRewriterFactory.Create(
                types,
                typeDefinitions,
                methods,
                methodInstances,
                symbols,
                constrainedTargets,
                staticInterfaceMethods,
                dispatchTargets,
                intrinsics),
            new ClosedTypeComparisonRewriter(
                _graphBuilders.Create(),
                calledMethods,
                calleeReaders.Comparisons,
                new ClosedTypeIdentityComparer(typeDefinitions)),
            new ExactObjectTypeRewriter(_graphBuilders.Create(), calledMethods, fields, new SoleRuntimeTypeClassifier(typeDefinitions),
                new NullableTypeResolver()),
            new ConstantTypeMaterializationRewriter(_graphBuilders.Create()),
            // Before Type.ToString() is inlined, which reads the type names file.
            .. TypeNames.KnownTypeNameRuleFactory.Create(calledMethods, symbols, typeNames, _graphBuilders.Create(),
                _stackValidators.Create(typeRepository, fields, methods), types, methods, methodInstances),
            new ReferenceTypeBoxRemover(typeDefinitions),
            new BoxedNullComparisonRewriter(_graphBuilders.Create(), boxPresences, new BoxedNullTestFolder()),
            new BoxedTypeTestRewriter(_graphBuilders.Create(), nullableTypes, relationships, boxPresences, new BoxedNullTestFolder()),
            // After the boxes those rules remove, what the types of the values left decide.
            .. optimizationSettings.Devirtualization == DevirtualizationPolicy.ExactType
                ? TypeFacts.TypeFactRuleFactory.Create(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                    calledMethods, fields, typeDefinitions, typeTests)
                : Array.Empty<IMethodRewriteRule>(),
            new NonReturningCallRewriter(calledMethods, calleeReaders.Returning),
            new KnownSizeRewriter(calledMethods, world.NativeIntegerSize),
            new KnownPlatformCheckRewriter(calledMethods, new ControlTargetFinder()),
            new BitCastCallRewriter(calledMethods, types, methods, methodInstances, symbols),
            new VectorElementReadRewriter(calledMethods, types, methods, methodInstances, symbols, new ControlTargetFinder()),
            new ConstantStaticFieldRewriter(fields, typeIdentities, typeDefinitions,
                calleeReaders.ConstructorStores, new ConstantFieldStorageReader(typeDefinitions)),
        ];
        return new MethodSpecializer(
        [
            .. beforeOrderTests,
            // A sort's test of its comparison, answered before folding takes the path the answer leaves. A comparison
            // is read as the rules above leave its body and its callees' (constrained calls direct, default comparers
            // devirtualized, boxed null tests decided); only compiles that analyze across methods read one.
            new DefaultOrder.DefaultOrderCallRewriter(calledMethods, KnownValueBodies(), knownArgumentValues,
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
                            dispatchTargets, knownDelegateCalls, typeTests),
                        new MethodSpecializer([ConstantBranchFoldingFactory.Create(_graphBuilders.Create())])),
                    new ConstantCallFoldingRule(
                        new KnownArguments.KnownConstantArgumentRewriter(KnownValueBodies(), knownArgumentValues, knownConstants),
                        new MethodSpecializer([ConstantBranchFoldingFactory.Create(_graphBuilders.Create())])),
                    // Where a copy's answered type test leaves only null, its calls pass null.
                    new KnownArguments.NullPathArgumentRewriter(_graphBuilders.Create(),
                        _stackValidators.Create(typeRepository, fields, methods),
                        new StackSlotOriginAnalyzer(new PushedValueCounter(calledMethods)),
                        new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()),
                        new KnownArguments.NullTestedArgumentReader()),
                    new KnownArguments.KnownArgumentCallSpecializer(KnownValueBodies(), calledMethods,
                        CachedDelegates(),
                        knownConstants,
                        TypeFacts.TypeFactRuleFactory.Analyzer(_graphBuilders.Create(),
                            _stackValidators.Create(typeRepository, fields, methods), calledMethods, fields),
                        ArgumentTypeTests(KnownArguments.KnownArgumentUseKind.TypeTest, KnownArguments.KnownArgumentUseKind.TypeComparison),
                        new KnownArguments.FixedArgumentValueSelector(knownArgumentValues,
                            new KnownArguments.KnownArgumentProfitClassifier(calleeArgumentUses, dispatchTargets, knownArgumentCopies,
                                knownDelegateCalls, knownConstants, typeTests),
                            new KnownArguments.ExactArgumentTypeSelector(
                                ArgumentTypeTests(KnownArguments.KnownArgumentUseKind.TypeComparison),
                                TypeFacts.TypeFactRuleFactory.Reader(calledMethods, unextendedClasses)),
                            new KnownArguments.KnownTypeAnswerReader(
                                ArgumentTypeTests(KnownArguments.KnownArgumentUseKind.TypeTest),
                                TypeFacts.TypeFactRuleFactory.Reader(calledMethods, typeDefinitions), typeTests)),
                        // The size modes leave a fusion no room for the methods of a collection and its enumerator, and calling them
                        // directly gains nothing by itself.
                        optimizationSettings.Mode == ManagedOptimizationMode.Speed
                            ? new KnownArguments.CalledArgumentTypeSelector(
                                ArgumentTypeTests(KnownArguments.KnownArgumentUseKind.Receiver),
                                TypeFacts.TypeFactRuleFactory.Reader(calledMethods, unextendedClasses))
                            : KnownArguments.UnselectedArgumentTypes.Instance),
                ]
                : Array.Empty<IMethodRewriteRule>(),
            // After folding, so a branch a constant decides is gone rather than turned into a select; a check that
            // ends an arm moves out of it, conditions chained with && and || merge first, so the arms they choose
            // between can be selected, and comparisons of the same operands read them once, so each can be computed
            // after its arms.
            .. optimizationSettings.ConditionalSelects == ConditionalSelectPolicy.Enabled
                ? [
                    new ThrowCheckHoister(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                        pureValues, argumentKinds, new BranchEntryCounter()),
                    new ConditionChainRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                        pureValues, new BranchEntryCounter()),
                    new RepeatedConditionOperandReuser(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods), new BranchEntryCounter()),
                    new ConditionalSelectRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods),
                        pureValues, argumentKinds, new BranchEntryCounter()),
                ]
                : Array.Empty<IMethodRewriteRule>(),
            // After the branches a folded check cut off are gone, with the last reads of the locals they used.
            new UnreadLocalStoreRewriter(_graphBuilders.Create(), effectFreeLoads),
        ]);
    }
}
