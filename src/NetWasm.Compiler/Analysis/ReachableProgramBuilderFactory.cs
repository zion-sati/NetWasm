// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Analysis;

internal sealed class ReachableProgramBuilderFactory(IAnalysisStepRecorder steps) : IReachableProgramBuilderFactory
{
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public IReachableProgramBuilder Create(
        IDelegateBindingPlanner delegateBindings,
        IObjectDispatchSharing objectDispatchSharing,
        IDispatchSiteTargetSelector siteTargets,
        Constants.IPreinitializedTypeResolver preinitializedTypes,
        ProgramTypesPolicy programTypes,
        bool verifiesRoundReuse = false) =>
        new ReachableProgramBuilder(
            delegateBindings,
            new SharedObjectCallClassifier(objectDispatchSharing),
            siteTargets,
            new AdmittedDispatchTargetSelector(),
            _steps,
            preinitializedTypes,
            programTypes,
            verifiesRoundReuse);
}
