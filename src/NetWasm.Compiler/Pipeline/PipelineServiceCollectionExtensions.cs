// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Analysis;
using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

internal static class PipelineServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerPipeline(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(CompilerParallelism.ForHost(
            OperatingSystem.IsBrowser(), Environment.ProcessorCount));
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
        services.AddSingleton<IMissingMemberBodyReaderFactory, MissingMemberBodyReaderFactory>();
        services.AddSingleton<INativeImportBinderFactory, NativeImportBinderFactory>();
        services.AddSingleton<INativeVariadicCallPlannerFactory, NativeVariadicCallPlannerFactory>();
        services.AddSingleton<INativeArchiveFunctionTypeReader, NetWasm.Compiler.Interop.NativeArchiveFunctionTypeReader>();
        services.AddSingleton<ICompilationPreparationBuilder,
            CompilationPreparationBuilder>();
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
        services.AddSingleton<ICompilationRootMapBuilder,
            CompilationRootMapBuilder>();
        services.AddSingleton<ICompilationEmissionBuilder,
            CompilationEmissionBuilder>();
        services.AddSingleton<ICompiledUnitStateFactory, CompiledUnitStateFactory>();
        // A compile that replays the last one resolves function indices from its kept plans.
        services.AddSingleton<NetWasm.Compiler.Wasm.Emission.Planning.IFunctionIndexResolverFactory,
            NetWasm.Compiler.Wasm.Emission.Planning.FunctionIndexResolverFactory>();
        // A last compile that cannot answer declines the cutoff.
        services.AddSingleton<EarlyCutoffEmitter>();
        services.AddSingleton<IEarlyCutoffEmitter>(provider =>
            new DecliningEarlyCutoffEmitter(provider.GetRequiredService<EarlyCutoffEmitter>()));
        services.AddSingleton<INetWasmModuleCompiler, NetWasmModuleCompilationPipeline>();
        services.AddSingleton<IManagedByRefMethodSummarizerFactory, ManagedByRefMethodSummarizerFactory>();
        services.AddSingleton<NetWasm.Compiler.Wasm.Units.IReplayMethodEmitterFactory,
            NetWasm.Compiler.Wasm.Units.ReplayMethodEmitterFactory>();
        services.TryAddSingleton<NetWasm.Compiler.Wasm.Emission.Methods.IExceptionGroupEnumerator,
            NetWasm.Compiler.Wasm.Emission.Methods.ExceptionGroupEnumerator>();
        services.AddSingleton<IEditedMethodAnalyzer, EditedMethodAnalyzer>();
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
        services.AddSingleton<NetWasm.Compiler.Metadata.Inputs.ICompilationInputReader,
            NetWasm.Compiler.Metadata.Inputs.CompilationInputReader>();
        services.AddSingleton<ICompilationInputDetector, CompilationInputDetector>();
        services.AddSingleton<ICompilationInputRecorder, CompilationInputRecorder>();
        services.AddSingleton<IImportParityVerifier, ImportParityVerifier>();
        services.AddSingleton<CompilationPipelineExecutor>();
        // A function over an engine limit repeats the compile with less inlining into its method.
        services.AddSingleton<ICompilationPipelineExecutor>(static provider =>
            new FunctionLimitRecompilingExecutor(provider.GetRequiredService<CompilationPipelineExecutor>()));
        services.AddSingleton<NetWasmCompilationPipeline>();
        return services;
    }
}
