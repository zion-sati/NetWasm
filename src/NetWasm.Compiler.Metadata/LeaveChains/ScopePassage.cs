// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.LeaveChains;

// The target each scope is passed on the way to, or Several for a scope passed on the way to two.
internal sealed record ScopePassage(IReadOnlyDictionary<int, int> Targets)
{
    public const int Several = int.MinValue;

    public bool Leads(int scope, int target) => Targets[scope] == target;
}
