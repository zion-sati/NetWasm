// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// The methods a reduction's calls may pass their arguments to, and those already worked out. Methods open in every pass
// are left out. Sites share their targets arrays, so an array's callees are found once a reduction for each argument
// count, not once per call and pass: finding them per call and pass took most of the reducer's time on the issue-253
// three-app at O3.
internal sealed class CallReach(MethodPlaces places, bool[] boundary, ProgramDictionary<string, DispatchCallSiteModel> sites)
{
    internal MethodPlaces Places { get; } = places;

    internal bool[] Boundary { get; } = boundary;

    internal ProgramDictionary<string, DispatchCallSiteModel> Sites { get; } = sites;

    internal Dictionary<(ImmutableArray<DispatchTargetModel> Targets, int Count), int[]> Arrays { get; } = [];

    internal int[]?[] Direct { get; } = new int[]?[boundary.Length];
}
