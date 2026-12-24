// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IStateTestReader
{
    // The test at the position, consuming the state less `start`, or null when it is none this knows.
    StateTest? Read(ImmutableArray<CilInstruction> instructions, int at, MoveNextRewrite rewrite, StateSet states, int start);
}
