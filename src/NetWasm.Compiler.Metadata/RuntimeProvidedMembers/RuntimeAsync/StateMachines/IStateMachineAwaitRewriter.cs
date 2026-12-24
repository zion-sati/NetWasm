// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IStateMachineAwaitRewriter
{
    // Rewrites the await whose builder call is at `call` to a runtime async one, its suspension and resumption gone, or
    // returns false when it is not written as Roslyn writes one. fieldsStay: the rewrite keeps the machine's field
    // accesses (an async iterator's), rather than turning them into locals and dropping their address (a state machine's).
    bool Rewrite(
        CilMethodBody moveNext,
        int call,
        int stateLocal,
        IReadOnlyDictionary<int, int> positions,
        bool[] temporaries,
        MoveNextRewrite rewrite,
        bool fieldsStay);
}
