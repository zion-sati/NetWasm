// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface IChainHopSelector
{
    // The hops of the leaves that go through scopes every leave passes towards the same target; the others keep their
    // leave as it is.
    ChainHops Select(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, LeaveExit> exits, ScopePassage passage);
}
