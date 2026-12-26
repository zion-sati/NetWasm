// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Inlines a method's calls round by round, with the rewrites that find more to inline, until a round inlines nothing or
// the last round is done.
internal interface IInliningRounds
{
    CilMethodBody Inline(ManagedMethodBody method);
}
