// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IConstrainedStackMatcher
{
    // Whether a candidate's parameters and result have the stack kinds the call's do, with the request's arguments substituted.
    bool Matches(MethodDefinitionModel candidate, ConstrainedCallTargetRequest request);
}
