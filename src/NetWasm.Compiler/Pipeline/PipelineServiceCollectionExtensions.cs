// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Analysis.SettledPrograms;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.Analysis.Suspensions;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.StackTraces;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Pipeline;

internal static class PipelineServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerPipeline(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(CompilerParallelism.ForHost(
            OperatingSystem.IsBrowser(), Environment.ProcessorCount));
        services.AddSingleton<ILargeStackWorkRunner>(LargeStackWorkRunnerFactory.Shared);
        services.AddSingleton<IIndexedWorkExecutor, IndexedWorkExecutor>();
        services.AddSingleton<IComponentExportMerger, ComponentExportMerger>();
        services.AddSingleton<IJsonEnumMemberNameValidator, JsonEnumMemberNameValidator>();
        services.AddSingleton<IComponentReachabilityValidator,
            ComponentReachabilityValidator>();
        services.AddSingleton<IPlainCoreModuleValidator, PlainCoreModuleValidator>();
        services.AddSingleton<IDeclinedJavaScriptBindingReporter, DeclinedJavaScriptBindingReporter>();
        // In the order the build prints their warnings.
        services.AddSingleton<IProgramWarningFinder, UnlinkedNativeImportFinder>();
        services.AddSingleton<IProgramWarningFinder, MissingMemberFinder>();
        services.AddSingleton<IProgramWarningFinder, JavaScriptHostRequirementFinder>();
        services.AddSingleton<IProgramWarningFinder, UnplannedAttributeQueryWarningFinder>();
        services.AddSingleton<IProgramWarningFinder, GenericRecursionFinder>();
        services.AddSingleton<IProgramWarningFinder, UndefinedUnsafeAccessorFinder>();
        services.AddSingleton<IProgramWarningFinder, UntypedDelegateMarshallingFinder>();
        services.AddSingleton<IJavaScriptHostMethodFinder, JavaScriptHostMethodFinder>();
        services.AddSingleton<IJavaScriptHostRequirementValidator, JavaScriptHostRequirementValidator>();
        services.AddSingleton<IProgramWarningCollector, ProgramWarningCollector>();
        services.AddSingleton<IProgramWarningReporter, ProgramWarningReporter>();
        services.AddSingleton<IMissingMemberBodyReaderFactory, MissingMemberBodyReaderFactory>();
        services.AddSingleton<IReturnedArgumentBodyReaderFactory, ReturnedArgumentBodyReaderFactory>();
        services.AddSingleton<INativeImportBinderFactory, NativeImportBinderFactory>();
        services.AddSingleton<IPlatformWorldNarrower>(static _ => new PlainCoreModuleWorldNarrower(new UnhostedWorldNarrower()));
        services.AddSingleton<INativeVariadicCallPlannerFactory, NativeVariadicCallPlannerFactory>();
        services.AddSingleton<INativeArchiveFunctionTypeReader, NetWasm.Compiler.Interop.NativeArchiveFunctionTypeReader>();
        services.AddSingleton<CompilationPreparationBuilder>();
        services.AddSingleton<IHotReloadRequestValidator, HotReloadRequestValidator>();
        services.AddSingleton<IEditHostImportFinder, EditHostImportFinder>();
        services.AddSingleton<ITypeNameReceiverFinder, TypeNameReceiverFinder>();
        services.AddSingleton<IAddedFieldStorageFinder, AddedFieldStorageFinder>();
        services.AddSingleton<IPatchLedgerOpener, PatchLedgerOpener>();
        services.AddSingleton<ICompilationPreparationBuilder>(static provider => new HotReloadPreparationBuilder(
            provider.GetRequiredService<CompilationPreparationBuilder>(), provider.GetRequiredService<IHotReloadRequestValidator>(),
            provider.GetRequiredService<IEditHostImportFinder>(), provider.GetRequiredService<ITypeNameReceiverFinder>(),
            provider.GetRequiredService<IAddedFieldStorageFinder>()));
        services.AddSingleton<IEditDependentMethodFinder, InlineDispatchCallerFinder>();
        services.AddSingleton<IEditDependentMethodFinder, TypeListingMethodFinder>();
        services.AddSingleton<ISlottedFunctionSelector, SlottedFunctionSelector>();
        services.AddSingleton<IRepeatedAnalysisPlanner, RepeatedAnalysisPlanner>();
        services.AddSingleton<IProgramReachabilityBuilder, ProgramReachabilityBuilder>();
        services.AddSingleton<ICompilationAnalysisBuilder,
            CompilationAnalysisBuilder>();
        services.AddSingleton<Splitting.ISettledProgramReader, Splitting.SettledProgramReader>();
        services.AddSingleton<Splitting.ILazyPieceBodyStubber, Splitting.LazyPieceBodyStubber>();
        services.AddSingleton<Splitting.IPieceMethodPlacer, Splitting.PieceMethodPlacer>();
        // The compile's analysis, over bodies that are settled: nothing rewrites them.
        services.AddSingleton<SettledMethodOptimizerFactory>();
        services.AddSingleton<CutReductionSelector>();
        services.AddSingleton<Splitting.IBeforeLoadAnalyzer>(static provider => new Splitting.BeforeLoadAnalyzer(
            ActivatorUtilities.CreateInstance<ProgramReachabilityBuilder>(provider,
                ActivatorUtilities.CreateInstance<WholeProgramAnalyzerFactory>(provider,
                    provider.GetRequiredService<SettledMethodOptimizerFactory>(), provider.GetRequiredService<CutReductionSelector>())),
            provider.GetRequiredService<Splitting.ILazyPieceBodyStubber>()));
        services.AddSingleton<Splitting.IIncomingBranchesFactory, Splitting.IncomingBranchesFactory>();
        services.AddSingleton<Splitting.ILazyLoadForwarderReader, Splitting.LazyLoadForwarderReader>();
        services.AddSingleton<Splitting.ISplitCallMatcher, Splitting.SplitCallMatcher>();
        services.AddSingleton<Splitting.ICodeSplittingRootFinder, Splitting.CodeSplittingRootFinder>();
        services.AddSingleton<Splitting.ICodeSplittingPlanner, Splitting.CodeSplittingPlanner>();
        services.AddSingleton<Splitting.ICodeSplittingPartitioner, Splitting.CodeSplittingPartitioner>();
        services.AddSingleton<Splitting.ICodeSplittingModuleCutter, Splitting.CodeSplittingModuleCutter>();
        services.AddSingleton<Splitting.ICodeSplittingHostValidator, Splitting.CodeSplittingHostValidator>();
        services.AddSingleton<ICompilationLayoutBuilder,
            CompilationLayoutBuilder>();
        services.AddSingleton<ICompilationRootMapBuilder, CompilationRootMapBuilder>();
        services.AddSingleton<IStartupSnapshotSelector, StartupSnapshotSelector>();
        services.AddSingleton<IEmissionPolicySelector, EmissionPolicySelector>();
        services.AddSingleton<IBoundedArrayCreationFinder, BoundedArrayCreationFinder>();
        services.AddSingleton<IEmissionRequestBuilder, EmissionRequestBuilder>();
        services.AddSingleton<IKeptLayoutReader, KeptLayoutReader>();
        services.AddSingleton<IUnitlessAnswerAdder, UnitlessAnswerAdder>();
        services.AddSingleton<IPatchableInstanceReader, PatchableInstanceReader>();
        services.AddSingleton<IPlannedTypeLister, PlannedTypeLister>();
        services.AddSingleton<IEmittedUnitCommitter, EmittedUnitCommitter>();
        services.AddSingleton<ITypeCaseReader, TypeCaseReader>();
        services.AddSingleton<ITypeCaseFinder, VirtualCallCaseFinder>();
        services.AddSingleton<ITypeCaseFinder, VirtualFunctionCaseFinder>();
        services.AddSingleton<IBranchEntryChecker, BranchEntryChecker>();
        services.AddSingleton<IKnownReceiverReader, KnownReceiverReader>();
        services.AddSingleton<ITypeCaseFinder, TypeListCaseFinder>();
        services.AddSingleton<IKeepObstacleReader, KeepObstacleReader>();
        services.AddSingleton<IKeptCompileDropper, KeptCompileDropper>();
        services.AddSingleton<KeptCompileWriter>();
        services.TryAddSingleton<IKeptCompileWriter>(static provider => provider.GetRequiredService<KeptCompileWriter>());
        services.AddSingleton<IProgramEmitterFactory, ProgramEmitterFactory>();
        services.AddSingleton<IProgramLowerer, ProgramLowerer>();
        services.AddSingleton<IUnnamedTypeFinder, UnnamedTypeFinder>();
        services.AddSingleton<ISidecarPlanner, SidecarPlanner>();
        services.AddSingleton<ICompilationEmissionBuilder,
            CompilationEmissionBuilder>();
        services.AddSingleton<ICallReplacementFingerprinter, CallReplacementFingerprinter>();
        services.AddSingleton<ICompiledUnitStateFactory, CompiledUnitStateFactory>();
        // A compile that replays the last one resolves function indices from its kept plans.
        services.AddSingleton<IFunctionIndexResolverFactory,
            FunctionIndexResolverFactory>();
        services.AddSingleton<IProgramMetadataServicesFactory, ProgramMetadataServicesFactory>();
        // A compile that replays the last one takes the build ID again as module emission does.
        services.AddSingleton<ISymbolBuildIdCalculator,
            SymbolBuildIdCalculator>();
        services.AddSingleton<ICompilationOptionsFingerprinter, CompilationOptionsFingerprinter>();
        services.AddSingleton<IKeptUnitStoreOpener, KeptUnitStoreOpener>();
        services.AddSingleton<IKeptCompilationReader, KeptCompilationReader>();
        services.TryAddSingleton<IKeptFunctionIndexReader, KeptFunctionIndexReader>();
        services.TryAddSingleton<IKeptPlanReader, KeptPlanReader>();
        services.AddSingleton<IRecordingDefinitionsFactory, RecordingDefinitionsFactory>();
        services.AddSingleton<IRemainingDefinitionsFactory, RemainingDefinitionsFactory>();
        services.AddSingleton<ISymbolSidecarReader, SymbolSidecarReader>();
        services.AddSingleton<IChangedSymbolNamesFactory, ChangedSymbolNamesFactory>();
        services.AddSingleton<ISymbolSidecarEditor, SymbolSidecarEditor>();
        services.AddSingleton<ISymbolRenamingPlanner>(static provider => new SelectedSymbolRenamingPlanner(
            new FullCompileSymbolRenamingPlanner(provider.GetRequiredService<ISymbolBuildIdCalculator>(), provider.GetRequiredService<ISymbolSidecarWriter>()),
            new AppendingSymbolRenamingPlanner(provider.GetRequiredService<ISymbolBuildIdCalculator>(), provider.GetRequiredService<ISymbolSidecarEditor>())));
        services.AddSingleton<ITypeSymbolIdReader, TypeSymbolIdReader>();
        services.TryAddSingleton<IStackTraceMethodClassifier,
            StackTraceMethodClassifier>();
        services.TryAddSingleton<IEditedSymbolPlanner, EditedSymbolPlanner>();
        services.TryAddSingleton<IMovedLineNamer, MovedLineNamer>();
        services.AddSingleton<ISymbolNumbererSelector>(static provider => new SymbolNumbererSelector(
            new FullCompileSymbolNumberer(provider.GetRequiredService<IStackTraceSourceLocationReader>()),
            new AppendingSymbolNumberer(provider.GetRequiredService<IStackTraceSourceLocationReader>(), provider.GetRequiredService<IChangedSymbolNamesFactory>(), provider.GetRequiredService<IEditedSymbolPlanner>(),
                provider.GetRequiredService<IMovedLineNamer>(),
                provider.GetRequiredService<IStackTraceMethodClassifier>())));
        services.AddSingleton<IPatchTypeNamePlanner, PatchTypeNamePlanner>();
        services.AddSingleton<IRunningNamePlanner, RunningNamePlanner>();
        services.AddSingleton<IPatchSymbolNamePlanner>(static _ => new PatchSymbolNamePlanner(NetWasm.Compiler.Wasm.Emission.WasmRuntimeImports.CreateCatalog()));
        services.AddSingleton<IKeptSymbolNamer, KeptSymbolNamer>();
        services.AddSingleton<IBuildIdReplacer, BuildIdReplacer>();
        services.AddSingleton<IModulePatcher>(static _ => ModulePatcherFactory.Create());
        services.AddSingleton<IModuleFunctionTypeReader, ModuleFunctionTypeReader>();
        services.AddSingleton<IModuleFunctionBodyReader, ModuleFunctionBodyReader>();
        services.AddSingleton<IEditedModuleWriter, EditedModuleWriter>();
        services.AddSingleton<IProgramItemHasher, ProgramItemHasher>();
        services.AddSingleton<IMethodInitializationTriggerClassifierFactory, MethodInitializationTriggerClassifierFactory>();
        services.AddSingleton<ICalledMethodReader>(static provider =>
        {
            var hasher = provider.GetRequiredService<IProgramItemHasher>();
            return new EveryCalledMethodReader(new DirectlyCalledMethodReader(hasher), new DispatchedMethodReader(hasher),
                new DelegateTargetMethodReader(hasher, provider.GetRequiredService<IMethodInitializationTriggerClassifierFactory>()), new AwaitedMethodNameReader(hasher));
        });
        services.AddSingleton<IEditedDelegateTargetReader, EditedDelegateTargetReader>();
        services.AddSingleton<IAppendableMethodClassifier, AppendableMethodClassifier>();
        services.AddSingleton<IMissingMethodFinder, MissingMethodFinder>();
        services.AddSingleton<IMissingInitializerFinder, MissingInitializerFinder>();
        services.AddSingleton<IAddedDefinitionReader, AddedDefinitionReader>();
        services.AddSingleton<IChangedMemberReader, ChangedMemberReader>();
        services.AddSingleton<ILookedUpMemberObstacleFinder, LookedUpMemberObstacleFinder>();
        services.AddSingleton<IWrittenLookupPlacer, WrittenLookupPlacer>();
        services.AddSingleton<IAddedDefinitionObstacleFinder, AddedMethodObstacleFinder>();
        services.AddSingleton<IAddedDefinitionObstacleFinder, AddedFieldObstacleFinder>();
        services.AddSingleton<IAddedDefinitionObstacleFinder, ReturnedMemberObstacleFinder>();
        services.AddSingleton<IAddedDefinitionObstacleFinder, LostStaticConstructorObstacleFinder>();
        services.AddSingleton<IAddedDefinitionObstacleFinder, ReannotatedExportObstacleFinder>();
        services.AddSingleton<IAddedDefinitionObstacleFinder, HeldConstantObstacleFinder>();
        services.AddSingleton<IReplacedFieldObstacleFinder, ReplacedFieldObstacleFinder>();
        services.AddSingleton<IAddedDefinitionObstacleFinder>(static provider => provider.GetRequiredService<IReplacedFieldObstacleFinder>());
        services.AddSingleton<IFirstStaticConstructorReader, FirstStaticConstructorReader>();
        services.AddSingleton<IInitialValueEffectFinder, IndirectCallEffectFinder>();
        services.AddSingleton<IInitialValueEffectFinder, AppCallEffectFinder>();
        services.AddSingleton<IInitialValueEffectFinder, AppFieldEffectFinder>();
        services.AddSingleton<IInitialValueEffectFinder, LiveObjectEffectFinder>();
        services.AddSingleton<ILiveObjectFinder, LiveObjectFinder>();
        services.AddSingleton<IInitialValueCodeReaderFactory, InitialValueCodeReaderFactory>();
        services.AddSingleton<IGivenStaticConstructorReader, GivenStaticConstructorReader>();
        services.AddSingleton<IInitialValueObstacleFinder, InitialValueObstacleFinder>();
        services.AddSingleton<IStaticConstructorObstacleFinder, StaticConstructorObstacleFinder>();
        services.AddSingleton<NetWasm.Compiler.Wasm.Emission.Instructions.Calls.ISharedVirtualDispatchPolicyFactory,
            NetWasm.Compiler.Wasm.Emission.Instructions.Calls.SharedVirtualDispatchPolicyFactory>();
        services.AddSingleton<IWrittenDispatchPlanner, WrittenDispatchPlanner>();
        services.AddSingleton<IChangedEnumReader, ChangedEnumReader>();
        services.AddSingleton<IRunningMethodFinder>(static provider => new ChangedEnumMethodFinder(new RunningMethodFinder(), provider.GetRequiredService<IChangedEnumReader>(),
            provider.GetRequiredService<IRemovedTypeFinderFactory>(), provider.GetRequiredService<IHeldCodeReader>()));
        services.AddSingleton<IUncompiledMethodSelector, UncompiledMethodSelector>();
        services.AddSingleton<IEditedCodeReadLedger, EditedCodeReadLedger>();
        services.AddSingleton<ILambdaClassClassifier, LambdaClassClassifier>();
        services.AddSingleton<IRunningTypeReader, RunningTypeReader>();
        services.AddSingleton<IRemovedTypeFinderFactory, RemovedTypeFinderFactory>();
        services.AddSingleton<IHeldDeclarationReader, HeldDeclarationReader>();
        services.AddSingleton<IHeldMethodReader, HeldMethodReader>();
        services.AddSingleton<IHeldCodeReader, HeldCodeReader>();
        services.AddSingleton<IListedTypeRule, UninitializedObjectRule>();
        services.AddSingleton<IListedTypeRule, StaticConstructorRule>();
        services.AddSingleton<IListedTypeRule, StructMarshallingRule>();
        services.AddSingleton<IListedTypeRule, ValueArrayRule>();
        services.AddSingleton<IListedTypeRule, SharedArrayRule>();
        services.AddSingleton<IListedTypeRule, NullableTypeRule>();
        services.AddSingleton<IListedTypeRule, ArrayElementRule>();
        services.AddSingleton<IListedTypeRule, DelegateTypeRule>();
        services.AddSingleton<IListedTypeRule, EnumTypeRule>();
        services.AddSingleton<IListedTypeRule, NamedEnumTextRule>();
        services.AddSingleton<IListedTypeRule, EnumTableRule>();
        services.AddSingleton<IConcernedCodeFinder, ConcernedCodeFinder>();
        services.AddSingleton<IMemberExecutionObstacleFinder, MemberExecutionObstacleFinder>();
        services.AddSingleton<IStructComparisonResolverFactory, StructComparisonResolverFactory>();
        services.AddSingleton<IEnumAnswerReader, EnumAnswerReader>();
        services.AddSingleton<StructComparisonCallReaderFactory>();
        services.AddSingleton<IInPlaceAnswerCallReaderFactory>(static provider =>
            new EnumAnswerCallReaderFactory(provider.GetRequiredService<StructComparisonCallReaderFactory>(), provider.GetRequiredService<IEnumAnswerReader>(), provider.GetRequiredService<ITypeFinderFactory>()));
        services.AddSingleton<IAnsweringMethodFinder, AnsweringMethodFinder>();
        services.AddSingleton<IRunningNumbersReader, RunningNumbersReader>();
        services.AddSingleton<IStaticInitializerGuardRemover, StaticInitializerGuardRemover>();
        services.AddSingleton<RunningProgramReader>();
        services.AddSingleton<IRunningProgramReader>(static provider => new DecliningRunningProgramReader(provider.GetRequiredService<RunningProgramReader>()));
        services.AddSingleton<IRunningCallableReader, RunningCallableReader>();
        services.AddSingleton<IRunningProgramPreparer, RunningProgramPreparer>();
        services.AddSingleton<IRunningLayoutComparer, RunningLayoutComparer>();
        services.AddSingleton<ITypeRegistrationPlanner>(static _ => new TypeRegistrationPlanner(NetWasm.Compiler.Wasm.Emission.WasmRuntimeImports.CreateCatalog()));
        services.AddSingleton<IRunningRegistrationPlanner>(static provider => new RunningRegistrationPlanner(provider.GetRequiredService<ITypeRegistrationPlanner>(),
            NetWasm.Compiler.Wasm.Emission.WasmRuntimeImports.CreateCatalog()));
        services.AddSingleton<IRunningPatchPlanner, RunningPatchPlanner>();
        services.AddSingleton<IBaseModuleChangeCollector, BaseModuleChangeCollector>();
        services.AddSingleton<IServedBuildIdentifier, ServedBuildIdentifier>();
        services.AddSingleton<IServedPatchPlanner, ServedPatchPlanner>();
        services.AddSingleton<IStaticImageReader>(static _ => StaticImageReaderFactory.Create());
        services.AddSingleton<IDataDifferenceFinder, DataDifferenceFinder>();
        services.AddSingleton<IRunningDataComparer, RunningDataComparer>();
        services.AddSingleton<IRunningModuleWriter>(static _ => RunningModuleWriterFactory.Create());
        services.AddSingleton<IModuleInterfaceComparer>(static _ => ModuleInterfaceComparerFactory.Create());
        services.AddSingleton<IFunctionIndexRelocator, FunctionIndexRelocator>();
        services.AddSingleton<IEmittedUnitRelocator, EmittedUnitRelocator>();
        services.AddSingleton<IModulePlacerFactory, ModulePlacerFactory>();
        services.AddSingleton<IProgramNumbersReader, ProgramNumbersReader>();
        services.AddSingleton<IEditedMethodCollector, EditedMethodCollector>();
        services.AddSingleton<IAppendedByRefEffectsReader, AppendedByRefEffectsReader>();
        services.AddSingleton<AppendedMethodPlacer>();
        services.AddSingleton<IAppendedMethodPlacer>(static provider => new InvokedDelegatePlacer(provider.GetRequiredService<AppendedMethodPlacer>(),
            provider.GetRequiredService<IInvokedDelegateReaderFactory>(), provider.GetRequiredService<IAppendedDelegateJoiner>()));
        services.AddSingleton<IInvokedDelegateReaderFactory>(static _ => new InvokedDelegateReaderFactory());
        services.AddSingleton<IAppendedDelegateJoiner, AppendedDelegateJoiner>();
        services.AddSingleton<NetWasm.Compiler.Analysis.IMethodContributionItemReaderFactory, NetWasm.Compiler.Analysis.AppendableItemReaderFactory>();
        services.AddSingleton<IMissingProgramItemFinder, MissingProgramItemFinder>();
        services.AddSingleton<IWrittenCasePlacer, WrittenCasePlacer>();
        services.AddSingleton<IEditRoundRunner>(static provider => new NewReceiverRoundRunner(
            new NeededMethodRoundRunner(provider.GetRequiredService<IMissingMethodFinder>(), provider.GetRequiredService<IMissingInitializerFinder>()),
            provider.GetRequiredService<IAddedTypeReader>(), provider.GetRequiredService<IFirstMadeTypeReader>(), provider.GetRequiredService<IChangedOverrideReader>(),
            provider.GetRequiredService<IConcernedCodeFinder>(), provider.GetRequiredService<IAnsweringMethodFinder>(),
            provider.GetRequiredService<IMemberExecutionObstacleFinder>()));
        services.AddSingleton<IAppendedInitializerJoiner, AppendedInitializerJoiner>();
        services.AddSingleton<IGivenStaticConstructorJoiner, GivenStaticConstructorJoiner>();
        services.AddSingleton<IAppendedInitializerPlacer, AppendedInitializerPlacer>();
        services.AddSingleton<IAddedTypeReader, AddedTypeReader>();
        services.AddSingleton<IFirstMadeTypeReader, FirstMadeTypeReader>();
        services.AddSingleton<IMadeTypeJoiner, MadeTypeJoiner>();
        services.AddSingleton<IChangedVirtualMethodReader, ChangedVirtualMethodReader>();
        services.AddSingleton<IChangedOverrideReader>(static provider => new ChangedEnumTextReader(
            ActivatorUtilities.CreateInstance<ChangedOverrideReader>(provider), provider.GetRequiredService<IChangedEnumReader>()));
        services.AddSingleton<IRuntimeTypeFactsClosurePlannerFactory, RuntimeTypeFactsClosurePlannerFactory>();
        services.AddSingleton<IFinalizerResolverFactory, FinalizerResolverFactory>();
        services.AddSingleton<IAddedTypeObstacleFinder, AddedTypeObstacleFinder>();
        services.AddSingleton<IDeclaredAttributeTypeReader>(static provider => new DeclaredAttributeTypeReader(new CustomAttributeDescriptorReaderFactory(),
            new PropertyAttributeDescriptorReaderFactory(), provider.GetRequiredService<IMetadataIdentityBaseTypeResolverFactory>(),
            provider.GetRequiredService<ITypeIdentityResolverFactory>(), provider.GetRequiredService<ITypeFinderFactory>()));
        services.AddSingleton<IAttributeTypeFilterFactory, AttributeTypeFilterFactory>();
        services.AddSingleton<AskedAttributeObstacleFinder>();
        services.AddSingleton<SelfAnsweringTypeObstacleFinder>();
        services.AddSingleton<IAddedTypeObstacleFinder>(static provider => new DescribedTypeObstacleFinder(provider.GetRequiredService<AskedAttributeObstacleFinder>(),
            provider.GetRequiredService<NetWasm.Compiler.Layout.ILayoutBaseTypeResolverFactory>()));
        services.AddSingleton<IAddedTypeObstacleFinder>(static provider => new DescribedTypeObstacleFinder(provider.GetRequiredService<SelfAnsweringTypeObstacleFinder>(),
            provider.GetRequiredService<NetWasm.Compiler.Layout.ILayoutBaseTypeResolverFactory>()));
        services.AddSingleton<IAddedTypeObstacleFinder, FoldedTypeObstacleFinder>();
        services.AddSingleton<IAddedTypeLayouter, AddedTypeLayouter>();
        services.AddSingleton<NetWasm.Compiler.Layout.IArrayInterfaceClassifier, NetWasm.Compiler.Layout.ArrayInterfaceClassifier>();
        services.AddSingleton<IAddedTypeRelationReader, AddedTypeRelationReader>();
        services.AddSingleton<IAppendedTypeEncoder, AppendedTypeEncoder>();
        services.AddSingleton<IAppendedTypeJoiner, AppendedTypeJoiner>();
        services.AddSingleton<IEnumListJoiner, EnumListJoiner>();
        services.AddSingleton<NetWasm.Compiler.Layout.ITypeObjectEncoder, NetWasm.Compiler.Layout.TypeObjectEncoder>();
        services.AddSingleton<NetWasm.Compiler.Layout.ITypeObjectRunFinder, NetWasm.Compiler.Layout.TypeObjectRunFinder>();
        services.AddSingleton<IAppendedTypeObjectPlacer, AppendedTypeObjectPlacer>();
        services.AddSingleton<NetWasm.Compiler.Core.StaticData.IStaticDataAllocatorFactory, NetWasm.Compiler.Core.StaticData.StaticDataAllocatorFactory>();
        services.AddSingleton<NetWasm.Compiler.Layout.IEnumMetadataBuilderFactory, NetWasm.Compiler.Layout.EnumMetadataBuilderFactory>();
        services.AddSingleton<IRuntimeTypeTableFactReader, RuntimeTypeTableFactReader>();
        services.AddSingleton<IAddedTypeEntryReader>(static _ => new ShapedTypeEntryReader(new AddedArrayEntryReader(), new AddedTypeEntryReader()));
        services.TryAddSingleton<NetWasm.Compiler.Layout.IRuntimeTypeTableEncoder, NetWasm.Compiler.Layout.RuntimeTypeTableEncoder>();
        services.AddSingleton<NetWasm.Compiler.Layout.IRuntimeTypeTableDecoder, NetWasm.Compiler.Layout.RuntimeTypeTableDecoder>();
        services.AddSingleton<NetWasm.Compiler.Layout.IRuntimeTypeTableExtender, NetWasm.Compiler.Layout.RuntimeTypeTableExtender>();
        services.AddSingleton<IAppendedTypeTableWriter, AppendedTypeTableWriter>();
        services.AddSingleton<IAppendedTypeNamer, AppendedTypeNamer>();
        services.AddSingleton<AppendedTypePlacer>();
        services.AddSingleton<IRemovedTypeNumberReader, RemovedTypeNumberReader>();
        services.AddSingleton<IAppendedTypePlacer>(static provider => new EnumTablePlacer(new MadeTypePlacer(new RemovedTypePlacer(
            new SharedArrayTypePlacer(provider.GetRequiredService<AppendedTypePlacer>(), new SharedArrayTableExtender(provider.GetRequiredService<NetWasm.Compiler.Layout.ISharedArrayTargetReader>()), provider.GetRequiredService<IStaticImageReader>(),
                NetWasm.Compiler.Wasm.Emission.WasmRuntimeImports.CreateCatalog()),
            provider.GetRequiredService<IAppendedTypeTableWriter>(), provider.GetRequiredService<ITypeRegistrationPlanner>()),
            provider.GetRequiredService<IFirstMadeTypeReader>(), provider.GetServices<IAddedTypeObstacleFinder>(), provider.GetRequiredService<IMadeTypeJoiner>()),
            provider.GetRequiredService<IChangedEnumReader>(), provider.GetRequiredService<IAddedStringPlacer>(), provider.GetRequiredService<NetWasm.Compiler.Core.StaticData.IStaticDataAllocatorFactory>(),
            provider.GetRequiredService<NetWasm.Compiler.Layout.IEnumMetadataBuilderFactory>(), provider.GetRequiredService<IEnumListJoiner>()));
        services.AddSingleton<IHeldItemReader, CalledFunctionItemReader>();
        // A delegate of such a method needs a function, so what the code makes one of is not among them.
        services.AddSingleton<IHeldItemReader>(static provider => new InlinedCallItemReader(new DirectlyCalledMethodReader(provider.GetRequiredService<IProgramItemHasher>())));
        services.AddSingleton<IHeldItemReader, AllocatedTypeItemReader>();
        services.AddSingleton<IHeldItemReader, RuntimeExceptionItemReader>();
        services.AddSingleton<IHeldItemReader, AppendableStaticFieldItemReader>();
        services.AddSingleton<IHeldItemReader, InstanceFieldItemReader>();
        services.AddSingleton<IHeldItemReader, AppendedTypeItemReader>();
        services.AddSingleton<IHeldItemReader, DefinedTypeItemReader>();
        services.AddSingleton<IHeldItemReader>(static provider => new DelegateMemberItemReader(provider.GetRequiredService<IInvokedDelegateReaderFactory>(),
            provider.GetRequiredService<IProgramItemHasher>()));
        services.AddSingleton<IHeldItemReader, StructComparisonItemReader>();
        services.AddSingleton<IHeldItemReader, ComparedDispatchItemReader>();
        services.AddSingleton<IHeldItemReader, EnumCallItemReader>();
        services.AddSingleton<IIntrinsicDemandReader, IntrinsicDemandReader>();
        services.AddSingleton<ICreatedArrayContributorFactory, CreatedArrayContributorFactory>();
        services.AddSingleton<IArrayDemandReader, ArrayDemandReader>();
        services.AddSingleton<ICreatedArrayReader, CreatedArrayReader>();
        services.AddSingleton<IEnumArrayReader, EnumArrayReader>();
        services.AddSingleton<ICreatedArrayObstacleFinder, CreatedArrayObstacleFinder>();
        services.AddSingleton<IStructMarshallingTypeFinderFactory, StructMarshallingTypeFinderFactory>();
        services.AddSingleton<IMarshalledTypeObstacleFinder, MarshalledTypeObstacleFinder>();
        services.AddSingleton<IFirstDelegateObstacleFinder, FirstDelegateObstacleFinder>();
        services.AddSingleton<IHeldTypeFieldClassifier, HeldTypeFieldClassifier>();
        services.AddSingleton<IHeldTypeQueryObstacleFinder, HeldTypeQueryObstacleFinder>();
        services.AddSingleton<IContributionObstacleFinder, ContributionObstacleFinder>();
        services.AddSingleton<NetWasm.Compiler.Analysis.Constants.IFoldedFieldReadFinderFactory,
            NetWasm.Compiler.Analysis.Constants.FoldedFieldReadFinderFactory>();
        services.AddSingleton<IFoldedReadObstacleFinder, FoldedReadObstacleFinder>();
        services.AddSingleton<IModuleImportObstacleFinder, ModuleImportObstacleFinder>();
        services.AddSingleton<IWarningObstacleFinder, WarningObstacleFinder>();
        services.AddSingleton<IEvaluatedMethodObstacleFinder, EvaluatedMethodObstacleFinder>();
        services.AddSingleton<IEditedFlowCallPairer, EditedFlowCallPairer>();
        services.AddSingleton<IEditedByRefEffectsReader, EditedByRefEffectsReader>();
        services.AddSingleton<IEditedMethodFactsDeriver, EditedMethodFactsDeriver>();
        services.AddSingleton<NetWasm.Compiler.Layout.IStringObjectEncoder, NetWasm.Compiler.Layout.StringObjectEncoder>();
        services.AddSingleton<IAddedStringPlacer, AddedStringPlacer>();
        services.AddSingleton<IEditedStringPlanner, EditedStringPlanner>();
        services.AddSingleton<IHeldTypeObjectFinder, HeldTypeObjectFinder>();
        services.AddSingleton<IAppendableStaticFieldClassifier, AppendableStaticFieldClassifier>();
        services.AddSingleton<IAppendableStaticFieldReader, AppendableStaticFieldReader>();
        services.AddSingleton<IEditedStaticFieldPlanner, EditedStaticFieldPlanner>();
        services.AddSingleton<IEditedStaticDataPlanner, EditedStaticDataPlanner>();
        services.AddSingleton<IEditedAnswerPlanner, EditedAnswerPlanner>();
        services.AddSingleton<IEditedMethodStructurer, EditedMethodStructurer>();
        services.AddSingleton<IEditedFilterPlacer, EditedFilterPlacer>();
        services.AddSingleton<IEditedExceptionGroupPlanner, EditedExceptionGroupPlanner>();
        services.TryAddSingleton<IStructuredExceptionGroupKeyFactory,
            StructuredExceptionGroupKeyFactory>();
        services.TryAddSingleton<NetWasm.Compiler.Wasm.Emission.Methods.IExceptionGroupEnumerator, NetWasm.Compiler.Wasm.Emission.Methods.ExceptionGroupEnumerator>();
        services.TryAddSingleton<IFilterNamer, FilterNamer>();
        services.TryAddSingleton<IFilterFuncletPlanner, FilterFuncletPlanner>();
        services.TryAddSingleton<IExceptionClauseTableEncoder, ExceptionClauseTableEncoder>();
        services.AddSingleton<IEditedRootMapPlanner, EditedRootMapPlanner>();
        services.AddSingleton<IEditedFunctionEmitter, EditedFunctionEmitter>();
        services.AddSingleton<IEditedMethodPatcher, EditedMethodPatcher>();
        services.AddSingleton<IFunctionBodyReader>(static _ => FunctionBodyReaderFactory.Create());
        services.AddSingleton<IRuntimeFeatureObstacleFinder>(static provider => new RuntimeFeatureObstacleFinder(
            NetWasm.Compiler.Wasm.Emission.WasmRuntimeImports.CreateCatalog(),
            new NetWasm.Compiler.Wasm.Emission.UnusedImports.ImportFeatureReader(),
            new NetWasm.Compiler.Wasm.Emission.UnusedImports.NamedFeatureReader(new NetWasm.Compiler.Wasm.Units.WasmIndexOperandScanner()),
            provider.GetRequiredService<IFunctionBodyReader>()));
        services.AddSingleton<IEditedMethodDescriber, EditedMethodDescriber>();
        services.AddSingleton<IWholeCompileReporter, WholeCompileReporter>();
        // A last compile that cannot answer declines the cutoff.
        services.AddSingleton<EarlyCutoffEmitter>();
        services.AddSingleton<IEarlyCutoffEmitter>(provider =>
            new DecliningEarlyCutoffEmitter(provider.GetRequiredService<EarlyCutoffEmitter>()));
        services.AddSingleton<INetWasmModuleCompiler, NetWasmModuleCompilationPipeline>();
        services.AddSingleton<IManagedByRefMethodSummarizerFactory, ManagedByRefMethodSummarizerFactory>();
        services.AddSingleton<NetWasm.Compiler.Wasm.Units.IUnitTypeResolverFactory,
            NetWasm.Compiler.Wasm.Units.UnitTypeResolverFactory>();
        services.TryAddSingleton<NetWasm.Compiler.Wasm.Emission.Methods.Batches.ISingleBodyEmitter,
            NetWasm.Compiler.Wasm.Emission.Methods.Batches.SingleBodyEmitter>();
        services.AddSingleton<NetWasm.Compiler.Wasm.Units.IReplayMethodEmitterFactory,
            NetWasm.Compiler.Wasm.Units.ReplayMethodEmitterFactory>();
        services.TryAddSingleton<NetWasm.Compiler.Wasm.Emission.Methods.IExceptionGroupCodeReader,
            NetWasm.Compiler.Wasm.Emission.Methods.ExceptionGroupCodeReader>();
        services.TryAddSingleton<NetWasm.Compiler.Wasm.Emission.Methods.ISequenceRegionReader,
            NetWasm.Compiler.Wasm.Emission.Methods.SequenceRegionReader>();
        services.TryAddSingleton<NetWasm.Compiler.Wasm.Emission.Methods.IExceptionGroupEnumerator,
            NetWasm.Compiler.Wasm.Emission.Methods.ExceptionGroupEnumerator>();
        services.AddSingleton<IStandaloneMethodAnalysisFactory, StandaloneMethodAnalysisFactory>();
        services.AddSingleton<IEditedMethodAnalyzerFactory, EditedMethodAnalyzerFactory>();
        services.AddKeptPrograms();
        services.AddSingleton<NetWasm.Compiler.Wasm.Units.IUnitExceptionGroupDescriber,
            NetWasm.Compiler.Wasm.Units.UnitExceptionGroupDescriber>();
        services.AddSingleton<NetWasm.Compiler.Wasm.Units.IMethodOutlineBuilder,
            NetWasm.Compiler.Wasm.Units.MethodOutlineBuilder>();
        services.AddSingleton<NetWasm.Compiler.Wasm.Units.IMethodOutlineProviderFactory,
            NetWasm.Compiler.Wasm.Units.CompiledUnitOutlinesFactory>();
        services.AddSingleton<ICompilationMetadataStage, CompilationMetadataStage>();
        services.AddSingleton<ICompilationDiagnosticTraceStage,
            CompilationDiagnosticTraceStage>();
        services.AddSingleton<ICompilationComplexityStage, CompilationComplexityStage>();
        services.AddSingleton<ICompilationTimestampReader, CompilationTimestampReader>();
        services.AddSingleton<ICompilationElapsedTimeCalculator,
            CompilationElapsedTimeCalculator>();
        services.AddSingleton<ICompilationMetricsRequestFactory,
            CompilationMetricsRequestFactory>();
        services.AddSingleton<ICompilerDiagnosticOriginBinder, CompilerDiagnosticOriginBinder>();
        services.AddSingleton<ICompilerDiagnosticDependencyPathBinder, CompilerDiagnosticDependencyPathBinder>();
        services.AddSingleton<NetWasm.Compiler.Metadata.Inputs.ICompilationInputReader>(
            _ => NetWasm.Compiler.Metadata.Inputs.CompilationInputReaderFactory.Create());
        services.AddSingleton<NetWasm.Compiler.Metadata.Inputs.IAssemblyInputComparer,
            NetWasm.Compiler.Metadata.Inputs.AssemblyInputComparer>();
        services.AddSingleton<NetWasm.Compiler.Metadata.Inputs.ICompilationInputComparer,
            NetWasm.Compiler.Metadata.Inputs.CompilationInputComparer>();
        services.AddSingleton<NetWasm.Compiler.Metadata.Inputs.IInputChangeReportWriter,
            NetWasm.Compiler.Metadata.Inputs.InputChangeReportWriter>();
        services.AddSingleton<ICompileIdSource, RandomCompileIdSource>();
        services.TryAddSingleton<ICompilationInputLoader, CompilationInputLoader>();
        services.TryAddSingleton<ILastCompilationInputReader, LastCompilationInputReader>();
        services.AddSingleton<IKeptDefinitionSelector, KeptDefinitionSelector>();
        services.TryAddSingleton<ILastAssemblyFileReader, OverwrittenAssemblyFileReader>();
        services.AddSingleton<IOlderImageKeeper, OlderImageKeeper>();
        services.AddSingleton<ICompilationInputDetector, CompilationInputDetector>();
        services.AddSingleton<IEarlyCutoffPreconditions, EarlyCutoffPreconditions>();
        services.AddSingleton<IEarlyCutoffJudge, EarlyCutoffJudge>();
        services.AddSingleton<IContributionReportWriter, ContributionReportWriter>();
        services.AddSingleton<IMethodContributionAttacher, MethodContributionAttacher>();
        services.TryAddSingleton<ICompilationInputCommitter, CompilationInputCommitter>();
        services.AddSingleton<CompilationInputRecorder>();
        services.TryAddSingleton<ICompilationInputRecorder>(static provider => provider.GetRequiredService<CompilationInputRecorder>());
        services.AddSingleton<IImportParityVerifier, ImportParityVerifier>();
        services.AddSingleton<CompilationAnalysisStage>();
        services.AddSingleton<IPrecedingCodeReader, PrecedingCodeReader>();
        services.AddSingleton<ISuspensionPointReader, SuspensionPointReader>();
        services.AddSingleton<ISuspensionCollector, SuspensionCollector>();
        services.AddSingleton<IKeptSuspensionReader, KeptSuspensionReader>();
        services.AddSingleton<ISuspensionChangeClassifier, SuspensionChangeClassifier>();
        services.AddSingleton<ISourceMethodNamer, SourceMethodNamer>();
        services.AddSingleton<IProgramObstacleFinder, MovedSuspensionFinder>();
        services.AddSingleton<IProgramObstacleFinder, ExpressionAddedFieldFinder>();
        services.AddSingleton<IProgramObstacleFinder, ImportedModuleFinder>();
        services.AddSingleton<ICompilationAnalysisStage>(static provider => new RunningProgramAnalysisStage(
            provider.GetRequiredService<CompilationAnalysisStage>(), provider.GetRequiredService<IFieldRepositoryFactory>(),
            provider.GetRequiredService<ISuspensionCollector>(), provider.GetServices<IProgramObstacleFinder>()));
        services.AddSingleton<ICompilationEmissionStage, CompilationEmissionStage>();
        services.AddSingleton<IEmittedModuleFinisher, LinkedLaterModuleFinisher>();
        services.AddSingleton<ICompilationEntryStage, CompilationEntryStage>();
        services.AddSingleton<ICompilationFailureReporter, CompilationFailureReporter>();
        services.AddSingleton<ICompilationKeeper, CompilationKeeper>();
        services.AddSingleton<ICompilationLayoutStage, CompilationLayoutStage>();
        services.AddSingleton<ICompilationResultStage, CompilationResultStage>();
        services.AddSingleton<ICompilationRootMapStage, CompilationRootMapStage>();
        services.AddSingleton<ICompilationRunCounter, CompilationRunCounter>();
        services.TryAddSingleton<IFullCompileAdmitter, FullCompileAdmitter>();
        services.AddSingleton<ICompilationStageStarter, CompilationStageStarter>();
        services.AddSingleton<IEarlyCutoffVerifier, EarlyCutoffVerifier>();
        services.AddSingleton<IEmittedProgramReportStage, EmittedProgramReportStage>();
        services.AddSingleton<IImportParityChecker, ImportParityChecker>();
        services.AddSingleton<IInteropManifestStage, InteropManifestStage>();
        services.AddSingleton<IPatchedCompilationKeeper, PatchedCompilationKeeper>();
        services.AddSingleton<IProgramMetadataOpener, ProgramMetadataOpener>();
        services.AddSingleton<IProgramMetadataStage, ProgramMetadataStage>();
        services.AddSingleton<CompilationPipelineExecutor>();
        services.AddSingleton(_ => new Barebones.BarebonesPipeline(services));
        services.AddSingleton<ICompilationPipelineExecutor>(static provider =>
            new ProgramKindExecutor(
                CreateExecutor(provider.GetRequiredService<CompilationPipelineExecutor>(), provider.GetRequiredService<IStaticImageReader>()),
                provider.GetRequiredService<Barebones.BarebonesPipeline>()));
        services.AddSingleton<NetWasmCompilationPipeline>();
        return services;
    }

    // One kind's pipeline, from the services registered for it. A function over an engine limit repeats the compile with less
    // inlining into its method.
    internal static ICompilationPipelineExecutor CreateExecutor(CompilationPipelineExecutor pipeline, IStaticImageReader images) => new FunctionSlottingExecutor(
        new FunctionLimitRecompilingExecutor(pipeline),
        FunctionSlotWriterFactory.Create(),
        new PatchBuilder(PatchModuleWriterFactory.Create()),
        new LoadPatchBuilder(images, PatchModuleWriterFactory.Create()),
        HotReloadBuildWriterFactory.Create());
}
