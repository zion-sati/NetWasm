// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Runtime.Pack.Materialization;

namespace NetWasm.Compiler.Tests.Correctness;

internal static class LinkedCorpusServiceCollectionExtensions
{
    public static IServiceCollection AddLinkedCorpusBuild(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<ILinkedCorpusBuildPlanFactory, LinkedCorpusBuildPlanFactory>();
        services.AddSingleton<ILinkedCorpusBuildExecutor, LinkedCorpusBuildExecutor>();
        services.AddSingleton<ILinkedRuntimeCallRedirector>(_ => new LinkedRuntimeCallRedirector(
            new RuntimeLayoutReader(), new RuntimeIndirectCallRedirector()));
        services.AddSingleton(new LinkedCorpusToolEnvironment(
            Environment.GetEnvironmentVariable("NETWASM_EMSDK_ROOT"),
            Environment.GetEnvironmentVariable("NETWASM_NODE_PATH"),
            Environment.GetEnvironmentVariable("NETWASM_WASM_TOOLS_PATH"),
            Environment.GetEnvironmentVariable("NETWASM_CORPUS_COLLECTOR"),
            Environment.GetEnvironmentVariable("NETWASM_CORPUS_GC_STRESS"),
            Environment.GetEnvironmentVariable("NETWASM_CORPUS_CHECK_MEMORY"),
            Environment.GetEnvironmentVariable(TestBash.EnvironmentVariable)));
        services.AddSingleton<ILinkedCorpusToolPathsProvider,
            LinkedCorpusToolPathsProvider>();
        services.AddSingleton<ICorpusArtifactFingerprint,
            CorpusArtifactFingerprint>();
        services.AddSingleton<ILinkedCorpusObservationRequestFactory,
            LinkedCorpusObservationRequestFactory>();
        services.AddSingleton<ILinkedCorpusObservationRequestWriter,
            LinkedCorpusObservationRequestWriter>();
        services.AddSingleton<ILinkedCorpusObservationResponseParser,
            LinkedCorpusObservationResponseParser>();
        services.AddSingleton<ILinkedCorpusObservationResponseReader,
            LinkedCorpusObservationResponseReader>();
        services.AddSingleton<ILinkedCorpusObservationProcess,
            LinkedCorpusObservationProcess>();
        services.AddSingleton<ICorpusStartupSnapshotPolicy>(_ => new CorpusStartupSnapshotPolicy(
            new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver())));
        services.AddSingleton<ILinkedCorpusOracleRunner,
            LinkedCorpusOracleRunner>();
        services.AddSingleton(new LinkedCorpusReceiptEnvironment(
            Environment.GetEnvironmentVariable("NETWASM_CORPUS_RECEIPTS")));
        services.AddSingleton<ILinkedCorpusReceiptDestinationValidator,
            LinkedCorpusReceiptDestinationValidator>();
        services.AddSingleton<ILinkedCorpusQualificationReceiptWriter,
            LinkedCorpusQualificationReceiptWriter>();
        return services;
    }
}
