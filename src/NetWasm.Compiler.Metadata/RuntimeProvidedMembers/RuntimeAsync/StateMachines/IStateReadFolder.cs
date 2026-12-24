// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IStateReadFolder
{
    // Folds the test consuming the read of the cached state at `index`, when the state can hold any of `states`: to a
    // branch or to nothing when every state gives it the same outcome. `positions` are the instructions' by offset.
    StateFold Fold(
        ImmutableArray<CilInstruction> instructions,
        int index,
        IReadOnlyDictionary<int, int> positions,
        MoveNextRewrite rewrite,
        StateSet states);
}
