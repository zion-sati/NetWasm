// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Analysis.Delegates;

namespace NetWasm.Compiler.Analysis;

internal interface IReachableProgramBuilderFactory
{
    IReachableProgramBuilder Create(
        IDelegateBindingPlanner delegateBindings,
        IObjectDispatchSharing objectDispatchSharing,
        IDispatchSiteTargetSelector siteTargets,
        Constants.IPreinitializedTypeResolver preinitializedTypes,
        ProgramTypesPolicy programTypes,
        bool verifiesRoundReuse = false);
}
