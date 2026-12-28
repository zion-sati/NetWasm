// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal static class KeptProgramServiceCollectionExtensions
{
    public static IServiceCollection AddKeptPrograms(this IServiceCollection services)
    {
        services.AddSingleton<IKeptProgramPartWriterFactory, KeptProgramPartWriterFactory>();
        services.AddSingleton<IKeptProgramSerializer, KeptProgramSerializer>();
        services.AddSingleton<IKeptProgramWriterFactory, KeptProgramWriterFactory>();
        services.AddSingleton<IKeptProgramReaderFactory, KeptProgramReaderFactory>();
        services.AddSingleton<IKeptProgramDeserializerFactory, KeptProgramDeserializerFactory>();
        services.AddSingleton<IKeptIdentityPlanner, KeptIdentityPlanner>();
        services.AddSingleton<IKeptIdentityWriter, KeptIdentityWriter>();
        services.AddSingleton<IKeptIdentityReader, KeptIdentityReader>();
        services.AddSingleton<IKeptProgramObstacleFinder, KeptProgramObstacleFinder>();
        services.AddSingleton<IKeptProgramRecorder, KeptProgramRecorder>();
        services.AddSingleton<IKeptMethodAnalyzerFactory, KeptMethodAnalyzerFactory>();
        services.AddSingleton<IKeptProgramOpener, KeptProgramOpener>();
        services.AddSingleton<IUnkeptFieldFinder, UnkeptFieldFinder>();
        services.AddSingleton<IKeptStringPlanner, KeptStringPlanner>();
        services.AddSingleton<IKeptStringRestorer, KeptStringRestorer>();
        services.AddSingleton<IKeptProgramEditor, KeptProgramEditor>();
        services.AddSingleton<KeptProgramAnalyzer>();
        services.AddSingleton<IKeptProgramAnalyzer>(static provider => new DecliningKeptProgramAnalyzer(provider.GetRequiredService<KeptProgramAnalyzer>()));
        services.AddSingleton<IKeptProgramVerifier, KeptProgramVerifier>();
        services.AddSingleton<IProgramAnalysisStage, ProgramAnalysisStage>();
        return services;
    }
}
