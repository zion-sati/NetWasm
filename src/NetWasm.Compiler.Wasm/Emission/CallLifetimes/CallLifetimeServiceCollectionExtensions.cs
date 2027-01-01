// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes;

internal static class CallLifetimeServiceCollectionExtensions
{
    public static IServiceCollection AddScalarCallPreservation(this IServiceCollection services)
    {
        services.AddSingleton<IScalarCallLifetimePlanner>(provider => ScalarCallLifetimePlannerFactory.Create(
            new ControlFlowGraphBuilderFactory().Create(),
            new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            new LastingCallClassifier(CallingInstructionClassifier.Instance, provider.GetRequiredService<IRuntimeIntrinsicRegistry>())));
        services.AddSingleton<IScalarCallPreservationEmitter, ScalarCallPreservationEmitter>();
        return services;
    }
}
