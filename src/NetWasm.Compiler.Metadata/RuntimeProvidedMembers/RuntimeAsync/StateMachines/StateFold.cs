// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// What a fold of a state read did: folded the test away, kept it (it tells the states apart), or did not know it.
internal enum StateFold
{
    Folded,
    Kept,
    Unmatched,
}
