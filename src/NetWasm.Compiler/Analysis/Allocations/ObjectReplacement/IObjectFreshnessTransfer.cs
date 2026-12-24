// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IObjectFreshnessTransfer
{
    // Takes the state from the block's start to its end, in place, adding each point's to the handlers it can reach.
    ObjectFreshnessStep Transfer(ObjectReplacementMethod method, ObjectFreshnessFacts facts, ObjectFreshnessStates states,
        BasicBlock block, int[] state);
}
