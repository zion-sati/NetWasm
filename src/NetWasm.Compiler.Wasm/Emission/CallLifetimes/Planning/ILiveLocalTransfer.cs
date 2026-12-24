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

internal interface ILiveLocalTransfer
{
    // Moves the live candidate locals from after the instruction to before it: a load makes its local live, a store ends it.
    void Transfer(CilInstruction instruction, ImmutableHashSet<int> candidates, HashSet<int> live);
}
