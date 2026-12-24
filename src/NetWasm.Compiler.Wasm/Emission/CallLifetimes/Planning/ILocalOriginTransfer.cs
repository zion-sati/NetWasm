// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;

internal interface ILocalOriginTransfer
{
    // Moves the candidate locals whose value can come from a loop from before the instruction to after it: a store in a
    // loop makes its local one of them, a store outside a loop ends it.
    void Transfer(CilInstruction instruction, ImmutableHashSet<int> candidates, HashSet<int> origins, bool inLoop);
}
