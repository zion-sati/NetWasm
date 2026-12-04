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
        CompositeFormats.IToStringOnlyTypeClassifier toStringOnlyTypes)
    {
        var constrainedTargets = new ConstrainedCallTargetResolver(
            types,
            methods,
            methodImplementations);
        var stackEffects = new StackEffectResolver(calledMethods);
        var stackConsumers = new StackValueConsumerFinder(stackEffects);
        var calleeBodies = new CalleeMethodBodyReader(methodBodies);
        var effectFreeLoads = new EffectFreeLoadFinder(fields, typeRepository, new PreciseStaticConstructorClassifier(methods));
        var featureSwitches = new FeatureSwitchGetterValueSelector(world.FeatureSwitches,
            new FeatureSwitchStubValueSelector(world.FeatureSwitches));
        var switchDecided = new SwitchDecidedBranchPruner(calledMethods, featureSwitches);
        return new MethodSpecializer(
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
            new ImplicitCoercionRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
            // Second, so every later rule meets each leave on an empty stack, exiting a block.
            new LeaveRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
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
            new ClosedTypeContainsReferencesCallRewriter(calledMethods, symbols, typeDefinitions, fields),
            new InterlockedCallRewriter(calledMethods, symbols),
            new ActivatorCallRewriter(
                typeDefinitions,
                methods,
                methodInstances,
                symbols),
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
                typeDefinitions,
                methods,
                methodInstances,
                types,
                calledMethods,
                symbols,
                relationships,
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
            ConstantBranchFoldingFactory.Create(_graphBuilders.Create()),
            // After folding, so a branch a constant decides is gone rather than turned into a select; a check that
            // ends an arm moves out of it, and conditions chained with && and || merge first, so the arms they choose
            // between can be selected.
            .. optimizationSettings.ConditionalSelects == ConditionalSelectPolicy.Enabled
                ? [
                    new ThrowCheckHoister(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
                    new ConditionChainRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
                    new ConditionalSelectRewriter(_graphBuilders.Create(), _stackValidators.Create(typeRepository, fields, methods)),
                ]
                : Array.Empty<IMethodRewriteRule>(),
            // After the branches a folded check cut off are gone, with the last reads of the locals they used.
            new UnreadLocalStoreRewriter(_graphBuilders.Create(), effectFreeLoads),
        ]);
    }
}
