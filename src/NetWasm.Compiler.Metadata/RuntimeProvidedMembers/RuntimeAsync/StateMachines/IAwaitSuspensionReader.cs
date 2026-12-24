// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IAwaitSuspensionReader
{
    // The await whose builder call is at `call`, or null when it is not written as Roslyn writes one.
    AwaitSuspension? Read(ImmutableArray<CilInstruction> instructions, int call, int stateLocal, IReadOnlyDictionary<int, int> positions);
}
