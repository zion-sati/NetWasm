// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IUnseenSiteOpener
{
    // The methods open in one pass: the boundary's, and those a call the reducer does not see may reach.
    bool[] Open(bool[] boundary, ImmutableArray<ConstantCallEvaluation>[] calls, ProgramDictionary<string, DispatchCallSiteModel> sites,
        ILookup<string, DispatchCallSiteModel> declarations, MethodPlaces places);
}
