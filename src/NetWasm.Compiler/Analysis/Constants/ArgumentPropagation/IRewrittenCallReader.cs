// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IRewrittenCallReader
{
    // The method's calls after a rewrite of its body.
    MethodCalls Read(MethodCalls started, CilMethodBody rewritten, CallReach reach, NonNullCalls nonNull);
}
