// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IStateSwitchChainFolder
{
    // Folds the switch chain at `at`, which consumes the state (less `start`) read at `index`: where every state takes
    // the same case, or none, the chain goes, a branch to that case in its place; otherwise the cases no state takes go.
    StateFold Fold(ImmutableArray<CilInstruction> instructions, int index, int at, MoveNextRewrite rewrite, StateSet states, int start);
}
