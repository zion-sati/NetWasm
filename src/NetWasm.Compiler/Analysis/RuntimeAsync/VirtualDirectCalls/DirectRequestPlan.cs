// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;

// What the program's requests need: the bodies by canonical name, the methods that must decline the request as their first
// instruction, and for each body whose request a call cannot keep, the indices of those requests.
internal sealed record DirectRequestPlan(
    IReadOnlyDictionary<string, ManagedMethodBody> Bodies,
    IReadOnlySet<string> Declining,
    IReadOnlyDictionary<string, HashSet<int>> Dropped)
{
    public bool IsEmpty => Declining.Count == 0 && Dropped.Count == 0;

    // The bodies the plan rewrites.
    public IEnumerable<string> Names => Declining.Concat(Dropped.Keys).Distinct(StringComparer.Ordinal);
}
