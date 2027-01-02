// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface ICallArgumentPasser
{
    // The arguments on the walk's stack go to the callee's parameters, or to the site its targets take them from.
    void Pass(ValueWalk walk, MethodInstanceModel callee, string? site);
}
