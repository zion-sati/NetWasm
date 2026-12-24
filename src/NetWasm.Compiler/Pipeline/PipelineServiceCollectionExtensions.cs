// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Pipeline.Stages;

namespace NetWasm.Compiler.Pipeline;

internal static class PipelineServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerPipeline(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(CompilerParallelism.ForHost(
            OperatingSystem.IsBrowser(), Environment.ProcessorCount));
        services.AddSingleton<ILargeStackWorkRunner>(LargeStackWorkRunner.Shared);
        services.AddSingleton<IIndexedWorkExecutor, IndexedWorkExecutor>();
        services.AddSingleton<IComponentExportMerger, ComponentExportMerger>();
        services.AddSingleton<IJsonEnumMemberNameValidator, JsonEnumMemberNameValidator>();
        services.AddSingleton<IComponentReachabilityValidator,
            ComponentReachabilityValidator>();
        services.AddSingleton<IPlainCoreModuleValidator, PlainCoreModuleValidator>();
        services.AddSingleton<IUnlinkedNativeImportReporter, UnlinkedNativeImportReporter>();
        services.AddSingleton<IDeclinedJavaScriptBindingReporter, DeclinedJavaScriptBindingReporter>();
        services.AddSingleton<IMissingMemberReporter, MissingMemberReporter>();
        services.AddSingleton<IJavaScriptHostRequirementReporter, JavaScriptHostRequirementReporter>();
        services.AddSingleton<IUnplannedAttributeQueryReporter, UnplannedAttributeQueryReporter>();
        services.AddSingleton<IGenericRecursionReporter, GenericRecursionReporter>();
        services.AddSingleton<IUndefinedUnsafeAccessorReporter, UndefinedUnsafeAccessorReporter>();
        services.AddSingleton<IUntypedDelegateMarshallingReporter, UntypedDelegateMarshallingReporter>();
        services.AddSingleton<IMissingMemberBodyReaderFactory, MissingMemberBodyReaderFactory>();
        services.AddSingleton<INativeImportBinderFactory, NativeImportBinderFactory>();
        services.AddSingleton<INativeVariadicCallPlannerFactory, NativeVariadicCallPlannerFactory>();
        services.AddSingleton<INativeArchiveFunctionTypeReader, NetWasm.Compiler.Interop.NativeArchiveFunctionTypeReader>();
        services.AddSingleton<CompilationPreparationBuilder>();
        services.AddSingleton<IHotReloadRequestValidator, HotReloadRequestValidator>();
        services.AddSingleton<IPatchLedgerOpener, PatchLedgerOpener>();
        services.AddSingleton<ICompilationPreparationBuilder>(static provider => new HotReloadPreparationBuilder(
            provider.GetRequiredService<CompilationPreparationBuilder>(), provider.GetRequiredService<IHotReloadRequestValidator>()));
        services.AddSingleton<ISlottedFunctionSelector, SlottedFunctionSelector>();
        services.AddSingleton<IProgramReachabilityBuilder, ProgramReachabilityBuilder>();
        services.AddSingleton<ICompilationAnalysisBuilder,
            CompilationAnalysisBuilder>();
        services.AddSingleton<Splitting.IStubbingMethodBodyReaderFactory,
            Splitting.StubbingMethodBodyReaderFactory>();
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
        services.AddSingleton<CompilationRootMapBuilder>();
        services.AddSingleton<ICompilationRootMapBuilder>(provider =>
            new Barebones.BarebonesRootMapBuilder(provider.GetRequiredService<CompilationRootMapBuilder>()));
        services.AddSingleton<IStartupSnapshotSelector, StartupSnapshotSelector>();
        services.AddSingleton<IEmissionPolicySelector, EmissionPolicySelector>();
        services.AddSingleton<IEmissionRequestBuilder, EmissionRequestBuilder>();
        services.AddSingleton<IEmittedUnitCommitter, EmittedUnitCommitter>();
        services.AddSingleton<IProgramEmitterFactory, ProgramEmitterFactory>();
        services.AddSingleton<IProgramLowerer, ProgramLowerer>();
        services.AddSingleton<ISidecarPlanner, SidecarPlanner>();
        services.AddSingleton<ICompilationEmissionBuilder,
            CompilationEmissionBuilder>();
        services.AddSingleton<ICallReplacementFingerprinter, CallReplacementFingerprinter>();
        services.AddSingleton<ICompiledUnitStateFactory, CompiledUnitStateFactory>();
        // A compile that replays the last one resolves function indices from its kept plans.
        services.AddSingleton<NetWasm.Compiler.Wasm.Emission.Planning.IFunctionIndexResolverFactory,
            NetWasm.Compiler.Wasm.Emission.Planning.FunctionIndexResolverFactory>();
        services.AddSingleton<IProgramMetadataServicesFactory, ProgramMetadataServicesFactory>();
        // A compile that replays the last one takes the build ID again as module emission does.
        services.AddSingleton<NetWasm.Compiler.Wasm.Emission.Planning.ISymbolBuildIdCalculator,
            NetWasm.Compiler.Wasm.Emission.Planning.SymbolBuildIdCalculator>();
        services.AddSingleton<ICompilationOptionsFingerprinter, CompilationOptionsFingerprinter>();
        services.AddSingleton<IKeptCompilationReader, KeptCompilationReader>();
        services.AddSingleton<ISymbolRenamingPlanner, SymbolRenamingPlanner>();
        services.AddSingleton<IKeptSymbolNamer, KeptSymbolNamer>();
        services.AddSingleton<IBuildIdReplacer, BuildIdReplacer>();
        services.AddSingleton<IModuleDataAppender>(static _ => ModuleDataAppenderFactory.Create());
        services.AddSingleton<IMissingProgramItemFinder>(static _ => new MissingProgramItemFinder(
            NetWasm.Compiler.Analysis.MethodContributionComposition.AppendableItems(), new NetWasm.Compiler.Analysis.ProgramItemHasher()));
        services.AddSingleton<IContributionObstacleFinder, ContributionObstacleFinder>();
        services.AddSingleton<NetWasm.Compiler.Analysis.Constants.IFoldedFieldReadFinderFactory,
            NetWasm.Compiler.Analysis.Constants.FoldedFieldReadFinderFactory>();
        services.AddSingleton<IFoldedReadObstacleFinder, FoldedReadObstacleFinder>();
        services.AddSingleton<IEvaluatedMethodObstacleFinder, EvaluatedMethodObstacleFinder>();
        services.AddSingleton<IEditedFlowCallPairer, EditedFlowCallPairer>();
        services.AddSingleton<IEditedByRefEffectsReader, EditedByRefEffectsReader>();
        services.AddSingleton<IEditedMethodFactsDeriver, EditedMethodFactsDeriver>();
        services.AddSingleton<NetWasm.Compiler.Layout.IStringObjectEncoder, NetWasm.Compiler.Layout.StringObjectEncoder>();
        services.AddSingleton<IEditedStringPlanner, EditedStringPlanner>();
        services.AddSingleton<IEditedAnswerPlanner, EditedAnswerPlanner>();
        services.AddSingleton<IEditedMethodStructurer, EditedMethodStructurer>();
        services.AddSingleton<IExceptionGroupObstacleFinder, ExceptionGroupObstacleFinder>();
        services.AddSingleton<IEditedRootMapPlanner, EditedRootMapPlanner>();
        services.AddSingleton<IEditedFunctionEmitter, EditedFunctionEmitter>();
        services.AddSingleton<IEditedMethodPatcher, EditedMethodPatcher>();
        // A last compile that cannot answer declines the cutoff.
        services.AddSingleton<EarlyCutoffEmitter>();
        services.AddSingleton<IEarlyCutoffEmitter>(provider =>
            new DecliningEarlyCutoffEmitter(provider.GetRequiredService<EarlyCutoffEmitter>()));
        services.AddSingleton<INetWasmModuleCompiler, NetWasmModuleCompilationPipeline>();
        services.AddSingleton<IManagedByRefMethodSummarizerFactory, ManagedByRefMethodSummarizerFactory>();
        services.AddSingleton<NetWasm.Compiler.Wasm.Units.IUnitTypeResolverFactory,
            NetWasm.Compiler.Wasm.Units.UnitTypeResolverFactory>();
        services.AddSingleton<NetWasm.Compiler.Wasm.Units.IReplayMethodEmitterFactory,
            NetWasm.Compiler.Wasm.Units.ReplayMethodEmitterFactory>();
        services.TryAddSingleton<NetWasm.Compiler.Wasm.Emission.Methods.IExceptionGroupCodeReader,
            NetWasm.Compiler.Wasm.Emission.Methods.ExceptionGroupCodeReader>();
        services.TryAddSingleton<NetWasm.Compiler.Wasm.Emission.Methods.ISequenceRegionReader,
            NetWasm.Compiler.Wasm.Emission.Methods.SequenceRegionReader>();
        services.TryAddSingleton<NetWasm.Compiler.Wasm.Emission.Methods.IExceptionGroupEnumerator,
            NetWasm.Compiler.Wasm.Emission.Methods.ExceptionGroupEnumerator>();
        services.AddSingleton<IEditedMethodAnalyzer, EditedMethodAnalyzer>();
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
        services.AddSingleton<ICompilationInputDetector, CompilationInputDetector>();
        services.AddSingleton<IEarlyCutoffPreconditions, EarlyCutoffPreconditions>();
        services.AddSingleton<IEarlyCutoffJudge, EarlyCutoffJudge>();
        services.AddSingleton<IContributionReportWriter, ContributionReportWriter>();
        services.AddSingleton<IMethodContributionAttacher, MethodContributionAttacher>();
        services.AddSingleton<ICompilationInputRecorder, CompilationInputRecorder>();
        services.AddSingleton<IImportParityVerifier, ImportParityVerifier>();
        services.AddSingleton<Barebones.IBarebonesConstructReader, Barebones.ExceptionConstructReader>();
        services.AddSingleton<Barebones.IBarebonesConstructReader, Barebones.AllocationConstructReader>();
        services.AddSingleton<Barebones.IBarebonesConstructReader, Barebones.RuntimeConstructReader>();
        services.AddSingleton<Barebones.IBarebonesEntryPointValidator, Barebones.BarebonesEntryPointValidator>();
        services.AddSingleton<Barebones.IBarebonesModuleOptimizer, Barebones.BarebonesModuleOptimizer>();
        services.AddSingleton<Barebones.INativeLibraryFunctionValidator, Barebones.NativeLibraryFunctionValidator>();
        services.AddSingleton<Barebones.IBarebonesLibraryLinker, Barebones.BarebonesLibraryLinker>();
        services.AddSingleton<Barebones.INewObjectDescriber, Barebones.NewObjectDescriber>();
        services.AddSingleton<Barebones.ILibrarySiteAttributor, Barebones.LibrarySiteAttributor>();
        services.AddSingleton<Barebones.IBarebonesSiteFinder, Barebones.BarebonesSiteFinder>();
        services.AddSingleton<Barebones.IBarebonesSiteFormatter, Barebones.BarebonesSiteFormatter>();
        services.AddSingleton<Barebones.IBarebonesProgramChecker, Barebones.BarebonesProgramChecker>();
        services.AddSingleton<ICompilationAnalysisStage, CompilationAnalysisStage>();
        services.AddSingleton<ICompilationEmissionStage, CompilationEmissionStage>();
        services.AddSingleton<ICompilationEntryStage, CompilationEntryStage>();
        services.AddSingleton<ICompilationFailureReporter, CompilationFailureReporter>();
        services.AddSingleton<ICompilationKeeper, CompilationKeeper>();
        services.AddSingleton<ICompilationLayoutStage, CompilationLayoutStage>();
        services.AddSingleton<ICompilationResultStage, CompilationResultStage>();
        services.AddSingleton<ICompilationRootMapStage, CompilationRootMapStage>();
        services.AddSingleton<ICompilationRunCounter, CompilationRunCounter>();
        services.AddSingleton<ICompilationStageStarter, CompilationStageStarter>();
        services.AddSingleton<IEarlyCutoffVerifier, EarlyCutoffVerifier>();
        services.AddSingleton<IEmittedProgramReportStage, EmittedProgramReportStage>();
        services.AddSingleton<IImportParityChecker, ImportParityChecker>();
        services.AddSingleton<IInteropManifestStage, InteropManifestStage>();
        services.AddSingleton<IPatchedCompilationKeeper, PatchedCompilationKeeper>();
        services.AddSingleton<IProgramMetadataOpener, ProgramMetadataOpener>();
        services.AddSingleton<IProgramMetadataStage, ProgramMetadataStage>();
        services.AddSingleton<CompilationPipelineExecutor>();
        // A function over an engine limit repeats the compile with less inlining into its method.
        services.AddSingleton<ICompilationPipelineExecutor>(static provider => new FunctionSlottingExecutor(
            new FunctionLimitRecompilingExecutor(provider.GetRequiredService<CompilationPipelineExecutor>()),
            FunctionSlotWriterFactory.Create(),
            new PatchBuilder(PatchModuleWriterFactory.Create())));
        services.AddSingleton<NetWasmCompilationPipeline>();
        return services;
    }
}
