// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IOpenMethodFinder
{
    // Which methods stay open in every pass, by place in bodies.
    bool[] Find(ReachableProgram program, ReachabilityRoots roots, ManagedMethodBody[] bodies,
        DispatchCallSiteModel[] distinctSites, MethodPlaces places);
}
