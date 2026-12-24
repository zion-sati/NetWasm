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

// What the call lifetime analysis found at the start of each reachable block: the candidate locals live at its end, and
// the candidate locals whose current value can come from a loop on some path into it.
internal sealed record CallLifetimeFlow(
    IReadOnlyDictionary<int, HashSet<int>> LiveOut,
    IReadOnlyDictionary<int, HashSet<int>> OriginsIn);
